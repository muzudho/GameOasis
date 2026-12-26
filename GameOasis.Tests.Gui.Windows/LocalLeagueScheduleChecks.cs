namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Windows;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.LocalApplications;
using global::GameOasis.Shared.GameRecords;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui;

internal static class LocalLeagueScheduleChecks
{
    // Leave room for antivirus scanning before each fixture process starts.
    private static readonly TimeSpan FixtureStartupBudget = TimeSpan.FromSeconds(75);

    internal static async Task Run()
    {
        var origin = DateTimeOffset.Parse("2026-12-13T12:00:00Z");
        var period = TimeSpan.FromMinutes(15);
        var jitter = TimeSpan.FromSeconds(30);
        Check(LocalLeagueRun.NextAfter(origin, origin.AddMinutes(36), period) == origin.AddMinutes(45),
            "a late match must skip expired slots");
        Check(LocalLeagueRun.WithJitter(origin, jitter, 0) == origin - jitter &&
            LocalLeagueRun.WithJitter(origin, jitter, .5) == origin &&
            LocalLeagueRun.WithJitter(origin, jitter, 1) == origin + jitter, "jitter stays inside its configured bounds");
        var games = new[] { "Go", "Shogi", "Renju", "Chess" };
        Check(games.Select(game => LeagueHourRotation.NextSlot(LeagueHourRotation.ResolveStartMinute(game, null)!.Value, origin))
                .SequenceEqual(Enumerable.Range(0, 4).Select(index => origin.AddMinutes(index * 15))),
            "the hour rotation must allocate the four consecutive quarter-hour windows");
        Check(LeagueHourRotation.NextSlot(LeagueHourRotation.ResolveStartMinute("Shogi", null)!.Value, origin.AddMinutes(31)) == origin.AddMinutes(75),
            "a missed window must advance to that game's slot in the next hour");

        var directory = Path.Combine(Path.GetTempPath(), "game-oasis-league-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var previous = Environment.GetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable);
        Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, directory);
        try
        {
            var executable = Environment.ProcessPath!;
            if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                executable = Assembly.GetEntryAssembly()!.Location;
            LeaguePlayer Player(string id) => new(id, id, executable, "", null, new Dictionary<string, string>());
            var players = new[] { Player("first"), Player("second") };
            var ruleSelection = new LeagueRuleSelection("mixed", "random");
            var ruleSetups = new LocalLeagueSetupStore(Path.Combine(directory, "rule-setups"));
            var setupPath = ruleSetups.Save(null, "Reversi", true, players.Select(player => player.EntryId),
                75, 0, ruleSelection: ruleSelection);
            Check(ruleSetups.Load().Single() is { IntervalMinutes: 75 } saved && saved.RuleSelection == ruleSelection,
                "rule selection and 75-minute interval survive setup persistence");
            ruleSetups.Save(setupPath, "Reversi", false, players.Select(player => player.EntryId), 75, 0);
            Check(ruleSetups.Load().Single().RuleSelection is null, "legacy fixed setup remains supported");
            var entries = new LocalApplicationEntry[]
            {
                new("first", "Original", "engine", new Dictionary<string, string>()),
                new("first-league", "Trial", "engine", new Dictionary<string, string>()) { LegacyLeagueEntryId = "first" },
            };
            Check(ruleSetups.Load(entries).Single().EntryIds.SequenceEqual(["first", "second"]),
                "new setups may explicitly select the original entry");
            LocalLeague.Write(setupPath, ruleSetups.Load().Single() with { SchemaVersion = 1 });
            Check(ruleSetups.Load(entries).Single().EntryIds.SequenceEqual(["first-league", "second"]),
                "a pre-split league setup resolves its local entry without changing the opponent");
            var configured = ruleSelection.Apply(players[0], true);
            Check(configured.Options[LeagueRuleSelection.ModeOption] == "mixed" &&
                  configured.Options[LeagueRuleSelection.StockModeOption] == "random" &&
                  configured.Options[LeagueRuleSelection.ReverseOption] == "true" && players[0].Options.Count == 0,
                "rule options apply to a copy of the league player");
            using var deadline = new CancellationTokenSource(3 * FixtureStartupBudget);
            var now = DateTimeOffset.UtcNow;
            var go = new LeagueReservation(LeagueReservation.Version, Guid.NewGuid(), executable, "Go", "Go",
                players, true, TimeSpan.FromMilliseconds(1200), TimeSpan.Zero, now);
            var shogi = go with { Id = Guid.NewGuid(), GameKey = "Shogi", Game = "Shogi", Interval = period };
            var additional = go with { Id = Guid.NewGuid(), GameKey = "Fixture", Game = "Fixture game" };
            LeagueEventStore.Save(additional);
            Check(LeagueEventStore.Read(additional.Id).GameKey == "Fixture", "a declared new game can schedule a normal league");
            var additionalRotating = additional with { SchemaVersion = LeagueReservation.RotatingVersion, RotatingHour = true,
                Interval = LeagueHourRotation.Interval, HourlyStartMinute = 12, HourlyWindowMinutes = 7 };
            LeagueEventStore.Save(additionalRotating);
            var savedWindow = LeagueEventStore.Read(additionalRotating.Id);
            Check(LeagueHourRotation.Window(savedWindow) == TimeSpan.FromMinutes(7),
                "A new game's declared window duration survives reservation storage.");
            Check(LeagueHourRotation.Window(savedWindow with { HourlyWindowMinutes = null }) == TimeSpan.FromMinutes(15),
                "Existing reservations retain the default fifteen-minute window.");
            var firstSlot = origin.AddMinutes(12);
            var waiting = new LeagueEventStatus(firstSlot, firstSlot, LeagueEventPhase.Waiting, 0, 0, null, []);
            var repetition = new LeagueRepetition(origin, 0);
            Check(LocalLeagueRun.NextRoundStart(savedWindow, waiting, repetition, null, firstSlot.AddMinutes(6)) == firstSlot,
                "A new round can resume within the declared window.");
            Check(LocalLeagueRun.NextRoundStart(savedWindow, waiting, repetition, null, firstSlot.AddMinutes(7)) == firstSlot.AddHours(1),
                "A new round must wait for the next hour when the declared window has expired.");
            LeagueEventStore.SystemSuspend(additional.Id, discard: false);
            Check(LeagueEventStore.Listed().Single().CanResume && !LeagueEventStore.IsRequested(additional.Id),
                "Application shutdown suspends the saved league without deleting it");
            Check(LeagueEventStore.ReadResume(additional.Id) is null, "System suspension does not replace the configured interval");
            LeagueEventStore.AcknowledgeLifecycle(additional.Id, "suspended");
            Check(LeagueEventStore.IsLifecycleAcknowledged(additional.Id, "suspended"), "The scheduler acknowledges an orderly stop");
            LeagueEventStore.SystemResume(additional.Id);
            Check(!LeagueEventStore.IsLifecycleAcknowledged(additional.Id, "suspended") && LeagueEventStore.IsRequested(additional.Id),
                "Application restart preserves the previous reservation and clears only the suspension marker");
            Check(LeagueHourRotation.NextSlot(LeagueEventStore.Read(additionalRotating.Id), origin) == origin.AddMinutes(12),
                "a declared hour slot survives reservation persistence");
            LeagueEventStore.Exclude(additional.Id);
            CheckScheduleDisplay(go, shogi, origin);
            LeagueEventStore.Save(go);
            LeagueEventStore.Save(shogi);
            await CheckStatusUpdateWithReader(go, deadline.Token);
            var unsupported = go with { Id = Guid.NewGuid(), SchemaVersion = 99 };
            LocalLeague.Write(Path.Combine(LeagueEventStore.DirectoryPath, $"{unsupported.Id:N}.reservation.json"), unsupported);
            Check(LeagueEventStore.Listed().Length == 2, "an unsupported reservation must not hide other schedules or crash the monitor");
            using var shutdown = new CancellationTokenSource();
            var worker = LeagueScheduleWorker.RunAsync(shutdown.Token);
            try
            {
                await LeagueScheduleWorker.RunAsync(deadline.Token).WaitAsync(TimeSpan.FromSeconds(1));
                var active = LeagueEventStore.Listed();
                Check(active.Length == 2 && active.All(row => row.Status?.Phase == LeagueEventPhase.Waiting),
                    "both saved reservations are listed before either league plays");
                Check(!Directory.Exists(Path.Combine(directory, "Kifu")), "the first game must wait for the scheduled time");

                var sawPlaying = false;
                while (LeagueEventStore.Status(go.Id) is not { Completed: >= 3 })
                {
                    var state = LeagueEventStore.Status(go.Id);
                    Check(state?.Phase != LeagueEventPhase.Error, state?.Error ?? "the schedule worker failed");
                    sawPlaying |= state?.Phase == LeagueEventPhase.Playing;
                    await Task.Delay(30, deadline.Token);
                }
                Check(sawPlaying, "playing is visible in the persistent status");
                LeagueEventStore.Pause(go.Id);
                var records = Directory.GetFiles(Path.Combine(directory, "Kifu", "Go"), "match.txt", SearchOption.AllDirectories);
                Check(records.Length >= 3, "completed fixtures retain their records across rounds");
                Check(Directory.GetFiles(Path.Combine(directory, "Kifu", "Go"), "league.json", SearchOption.AllDirectories).Length >= 2,
                    "completing a round starts a new round");
                Check(LeagueEventStore.Listed().Single(row => row.IsActive).Reservation.Id == shogi.Id,
                    "pausing one leaves the other scheduled");
                Check(LeagueEventStore.Listed().Single(row => row.CanResume).Reservation.Id == go.Id,
                    "a paused reservation stays visible and can be resumed");
            }
            finally
            {
                shutdown.Cancel();
                await worker;
            }
            Check(LeagueEventStore.Listed().Single(row => row.IsActive).Reservation.Id == shogi.Id,
                "a worker shutdown keeps pending reservations available for restart");
            using var restartStop = new CancellationTokenSource();
            var restart = LeagueScheduleWorker.RunAsync(restartStop.Token);
            try
            {
                Check(LeagueEventStore.Status(shogi.Id)?.Phase == LeagueEventPhase.Waiting, "the new worker resumes pending reservations");
                LeagueEventStore.Pause(shogi.Id);
                Check(LeagueEventStore.Listed().All(row => row.CanResume), "both paused reservations stay visible");
            }
            finally
            {
                restartStop.Cancel();
                await restart;
            }

            var participants = Enumerable.Range(1, 6).Select(index => Player(index.ToString())).ToArray();
            Check(LocalLeague.RoundRobin(participants, true).Count() == 30, "six players with both sides produce thirty fixtures");
            var rotating = go with
            {
                Id = Guid.NewGuid(), SchemaVersion = LeagueReservation.RotatingVersion, Players = participants,
                Interval = LeagueHourRotation.Interval, CreatedAt = origin.AddHours(-1), RotatingHour = true,
            };
            LeagueEventStore.Save(rotating);
            LeagueEventStore.Update(rotating.Id, new(origin, origin, LeagueEventPhase.Waiting, 29, 29, null, []));
            using var rotation = new SemaphoreSlim(0, 1);
            using var roundDeadline = new CancellationTokenSource(FixtureStartupBudget);
            var finalFixture = LocalLeagueRun.RunAsync(rotating.Id, roundDeadline.Token, new FixedClock(origin.AddMinutes(1)), rotation);
            Check(!finalFixture.IsCompleted && LeagueEventStore.Status(rotating.Id)?.Phase == LeagueEventPhase.Waiting,
                "a rotation fixture must wait while the shared match slot is occupied");
            rotation.Release();
            await finalFixture;
            Check(LeagueEventStore.Status(rotating.Id) is { Phase: LeagueEventPhase.Finished, Completed: 30 } &&
                  LeagueEventStore.Listed().Single(row => row.Reservation.Id == rotating.Id).IsTerminal,
                "the rotation must stop after completing one round");
            var finished = LeagueEventStore.Status(rotating.Id)!;
            LeagueEventStore.SetRepetition(rotating.Id, 90);
            var repeating = LeagueEventStore.Listed().Single(row => row.Reservation.Id == rotating.Id);
            Check(repeating.IsActive && repeating.Repetition?.DelayMinutes == 90 &&
                EventScheduleWindow.NextStart(repeating, origin.AddMinutes(1)) == origin.AddHours(2),
                "repeat reactivates a finished league and waits for the next slot after the configured break");
            using (var cancelRepeat = new CancellationTokenSource())
            {
                var restartRound = LocalLeagueRun.RunAsync(rotating.Id, cancelRepeat.Token, new FixedClock(origin.AddMinutes(1)), rotation);
                Check(LeagueEventStore.Status(rotating.Id) is { Phase: LeagueEventPhase.Waiting, Completed: 30 } nextRound &&
                    nextRound.NextAt == origin.AddHours(2) && nextRound.Archive == finished.Archive,
                    "a saved repeat schedules another round and preserves the finished archive");
                cancelRepeat.Cancel();
                try { await restartRound; }
                catch (OperationCanceledException) when (cancelRepeat.IsCancellationRequested) { }
            }
            LeagueEventStore.SetRepetition(rotating.Id, null);
            LeagueEventStore.Update(rotating.Id, finished with
            {
                Slot = origin.AddHours(2), NextAt = origin.AddHours(2), Phase = LeagueEventPhase.Waiting,
                Completed = 59, ActiveIndex = 29,
            });
            await LocalLeagueRun.RunAsync(rotating.Id, roundDeadline.Token,
                new FixedClock(origin.AddHours(2).AddMinutes(1)), rotation);
            Check(LeagueEventStore.Status(rotating.Id) is { Phase: LeagueEventPhase.Finished, Completed: 60 },
                "disabling repetition stops at the end of the second round");
            using var resumeDeadline = new CancellationTokenSource(2 * FixtureStartupBudget);
            await CheckResumeAndExclude(go, players, directory, resumeDeadline.Token);
            using var discardDeadline = new CancellationTokenSource(2 * FixtureStartupBudget);
            await CheckFileDiscard(rotating, players, origin, discardDeadline.Token);
            CheckArchiveFailover(directory, origin);
            await CheckApplicationLifecycle(go, players, directory);
            Console.WriteLine("PASS: persisted schedules, recurring rounds, pause, resume, exclusion, file failure discard, and exclusive hourly rotation.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task CheckApplicationLifecycle(LeagueReservation template, LeaguePlayer[] players, string directory)
    {
        var previous = Environment.GetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable);
        var root = Path.Combine(directory, "application-lifecycle");
        Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, root);
        Directory.CreateDirectory(root);
        using var deadline = new CancellationTokenSource(3 * FixtureStartupBudget);
        try
        {
            async Task WaitFor(Func<bool> condition)
            {
                while (!condition()) await Task.Delay(50, deadline.Token);
            }

            var release = Path.Combine(root, "release");
            var heldPlayers = players.Select(player => player with { Options = new Dictionary<string, string> { ["fixtureRelease"] = release } }).ToArray();
            var reservation = template with { Id = Guid.NewGuid(), Players = heldPlayers, CreatedAt = DateTimeOffset.UtcNow, Interval = TimeSpan.FromSeconds(1) };
            LeagueEventStore.Save(reservation);
            var worker = LeagueScheduleWorker.RunAsync(deadline.Token);
            await WaitFor(() => LeagueEventStore.Status(reservation.Id)?.Phase == LeagueEventPhase.Playing);
            var lifecycle = new LeagueApplicationLifecycle();
            await WaitFor(() => lifecycle.ActiveActivities().Any(activity => activity.RemainingTime == "持ち時間 2:00 / 1:30"));
            LeagueEventStore.SystemSuspend(reservation.Id, discard: false);
            Check(!LeagueEventStore.IsLifecycleAcknowledged(reservation.Id, "suspended") && !worker.IsCompleted,
                "Shutdown waits while the current fixture is still playing");
            File.WriteAllText(release, "");
            await worker.WaitAsync(deadline.Token);
            Check(LeagueEventStore.Status(reservation.Id) is { Completed: 1 } && LeagueEventStore.IsLifecycleAcknowledged(reservation.Id, "suspended"),
                "Finishing shutdown retains the just-completed fixture and stops starting new matches");
            LeagueEventStore.SystemResume(reservation.Id);
            var resumed = LeagueScheduleWorker.RunAsync(deadline.Token);
            await WaitFor(() => LeagueEventStore.IsLifecycleAcknowledged(reservation.Id, "running"));
            var activity = lifecycle.ActiveActivities().Single(item => item.Target.Id == reservation.Id.ToString("N"));
            lifecycle.BeginResume(activity.Target);
            Check(LeagueEventStore.IsLifecycleAcknowledged(reservation.Id, "running"),
                "retrying a resumed league preserves its running acknowledgment");
            LeagueEventStore.SystemSuspend(reservation.Id, discard: false);
            await resumed.WaitAsync(deadline.Token);
            Check(LeagueEventStore.Status(reservation.Id)!.Completed >= 1, "Restart keeps previous results");
            LeagueEventStore.Exclude(reservation.Id);

            File.Delete(release);
            var discarded = reservation with { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
            LeagueEventStore.Save(discarded);
            var discardWorker = LeagueScheduleWorker.RunAsync(deadline.Token);
            await WaitFor(() => LeagueEventStore.Status(discarded.Id)?.Phase == LeagueEventPhase.Playing);
            LeagueEventStore.SystemSuspend(discarded.Id, discard: true);
            await discardWorker.WaitAsync(deadline.Token);
            Check(LeagueEventStore.Status(discarded.Id) is { Completed: 0, Discarded: 1 } state && state.Results.Single().Result.DiscardedByRequest,
                "Explicit shutdown discard stops the fixture without fabricating a winner");
        }
        finally { Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, previous); }
    }

    private static async Task CheckStatusUpdateWithReader(LeagueReservation league, CancellationToken token)
    {
        var scheduled = league.CreatedAt + league.Interval;
        var state = new LeagueEventStatus(scheduled, scheduled, LeagueEventPhase.Waiting, 0, 0, null, []);
        var id = league.Id;
        var statusFile = Path.Combine(LeagueEventStore.DirectoryPath, $"{id:N}.status.json");
        LeagueEventStore.Update(id, state);

        Task update;
        using (new FileStream(statusFile, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            update = Task.Run(() => LeagueEventStore.Update(id, state with { Completed = 1 }), token);
            while (!update.IsCompleted &&
                   !Directory.EnumerateFiles(LeagueEventStore.DirectoryPath, $"{id:N}.status.json.*.tmp").Any())
                await Task.Delay(10, token);
            await Task.Delay(150, token);
            Check(!update.IsCompleted, "a status update waits while another process reads the old state");
        }
        await update.WaitAsync(token);
        Check(LeagueEventStore.Status(id)?.Completed == 1, "the status is published after the reader releases the file");
        File.Delete(statusFile);
    }

    private static void CheckScheduleDisplay(LeagueReservation go, LeagueReservation shogi, DateTimeOffset now)
    {
        var goStart = now.AddMinutes(45);
        var shogiStart = now.AddMinutes(50);
        var first = new LeagueEventRow(go, new(goStart, goStart, LeagueEventPhase.Waiting, 0, 0, null, []), false, null);
        var second = new LeagueEventRow(shogi, new(shogiStart, shogiStart, LeagueEventPhase.Waiting, 0, 0, null, []), false, null);
        var third = second with { Reservation = shogi with { Id = Guid.NewGuid() } };
        (LeagueEventRow Row, DateTimeOffset? Start)[] starts =
            [(first, EventScheduleWindow.NextStart(first, now)), (third, shogiStart.AddMinutes(-1))];
        Check(EventScheduleWindow.ScheduleDifference(second, shogiStart, starts, now) == "［Go］の開始予定から 5 分後",
            "the nearest preceding start from another game is shown");
        Check(EventScheduleWindow.ScheduleDifference(second, shogiStart, starts, goStart) is null &&
              EventScheduleWindow.NextStart(first with { IsPaused = true }, now) is null,
            "elapsed or paused starts cannot be used as future schedule references");
        var resume = new LeagueResume(Guid.NewGuid(), now, 7, 60);
        Check(EventScheduleWindow.NextStart(second with { Resume = resume }, now) == now.AddMinutes(7),
            "the display uses a new initial delay before the worker has stored it");
    }

    private static async Task CheckResumeAndExclude(LeagueReservation template, LeaguePlayer[] players, string directory, CancellationToken token)
    {
        var release = Path.Combine(directory, "release-fixture");
        var releaseSecond = Path.Combine(directory, "release-second-fixture");
        var reservation = template with
        {
            Id = Guid.NewGuid(), GameKey = "Renju", Game = "Renju", Interval = TimeSpan.FromMinutes(15),
            Players =
            [
                players[0] with { Options = new Dictionary<string, string> { ["fixtureRelease"] = release } },
                players[1] with { Options = new Dictionary<string, string> { ["fixtureRelease"] = releaseSecond } },
            ],
        };
        var setups = new LocalLeagueSetupStore(Path.Combine(directory, "setups"));
        setups.Save(null, reservation.GameKey, reservation.Reverse, players.Select(player => player.EntryId), 15, 0);
        var id = reservation.Id;
        LeagueEventStore.Save(reservation);
        LeagueEventStore.Pause(id);
        LeagueEventStore.Resume(id, 3, 7);
        var resume = LeagueEventStore.ReadResume(id)!;
        var first = resume.RequestedAt.AddMinutes(3);
        var runner = LocalLeagueRun.RunAsync(id, token, new FixedClock(resume.RequestedAt));
        Check(LeagueEventStore.Status(id) is { Phase: LeagueEventPhase.Waiting } waiting && waiting.NextAt == first,
            "the first fixture waits for the configured delay");
        LeagueEventStore.Pause(id);
        await runner;

        LeagueEventStore.Resume(id, 0, 7);
        resume = LeagueEventStore.ReadResume(id)!;
        runner = LocalLeagueRun.RunAsync(id, token, new FixedClock(resume.RequestedAt));
        try
        {
            Check(LeagueEventStore.Status(id)?.Phase == LeagueEventPhase.Playing, "a zero-minute delay dispatches immediately");
            LeagueEventStore.Pause(id);
        }
        finally { File.WriteAllText(release, ""); }
        await runner;
        Check(LeagueEventStore.Status(id) is { Completed: 1, Results.Length: 1 } played &&
              played.Slot == resume.RequestedAt.AddMinutes(7), "pause preserves the active fixture and the recurring interval");

        LeagueEventStore.Resume(id, 5, 11);
        resume = LeagueEventStore.ReadResume(id)!;
        runner = LocalLeagueRun.RunAsync(id, token, new FixedClock(resume.RequestedAt));
        Check(LeagueEventStore.Status(id) is { Completed: 1, ActiveIndex: 1, Results.Length: 1 } resumed &&
              resumed.NextAt == resume.RequestedAt.AddMinutes(5), "resuming changes timing while keeping the round's progress");
        LeagueEventStore.Pause(id);
        await runner;

        LeagueEventStore.Resume(id, 0, 11);
        resume = LeagueEventStore.ReadResume(id)!;
        runner = LocalLeagueRun.RunAsync(id, token, new FixedClock(resume.RequestedAt));
        try
        {
            Check(LeagueEventStore.Status(id) is { Phase: LeagueEventPhase.Playing, ActiveIndex: 1 },
                "resuming keeps the next fixture in the original round");
            LeagueEventStore.Exclude(id);
            Check(LeagueEventStore.Exists(id) && !LeagueEventStore.IsRequested(id) &&
                  LeagueEventStore.Listed().All(row => row.Reservation.Id != id),
                "exclusion removes a league from the list and future dispatch without cancelling its current fixture");
        }
        finally { File.WriteAllText(releaseSecond, ""); }
        await runner;
        Check(LeagueEventStore.Status(id) is { Completed: 2 } excluded &&
              excluded.Results.All(game => File.Exists(game.Result.RecordPath)),
            "the excluded league keeps both game records");
        LeagueEventStore.Resume(id, 0, 11);
        Check(!LeagueEventStore.IsRequested(id) && LeagueEventStore.ReadResume(id)?.Id == resume.Id,
            "a stale resume action cannot bring an excluded league back");

        var setup = setups.Load().Single();
        var registered = reservation with
        {
            Id = Guid.NewGuid(), GameKey = setup.Game, Reverse = setup.Reverse,
            Players = setup.EntryIds.Select(entryId => players.Single(player => player.EntryId == entryId)).ToArray(),
            Interval = TimeSpan.FromMinutes(setup.IntervalMinutes!.Value),
        };
        LeagueEventStore.Save(registered);
        Check(LeagueEventStore.Listed().Single(row => row.IsActive).Reservation.Id == registered.Id,
            "the saved setup can be registered again with a fresh schedule");
    }

    private static async Task CheckFileDiscard(LeagueReservation template, LeaguePlayer[] players, DateTimeOffset start,
        CancellationToken token)
    {
        var reservation = template with
        {
            Id = Guid.NewGuid(),
            Players = [players[0] with { Options = new Dictionary<string, string> { ["failRecord"] = "true" } }, players[1]],
        };
        var id = reservation.Id;
        LeagueEventStore.Save(reservation);
        LeagueEventStore.Update(id, new(start, start, LeagueEventPhase.Waiting, 0, 0, null, []));
        var first = LocalLeagueRun.RunAsync(id, token, new FixedClock(start));
        LeagueEventStatus? waiting;
        while ((waiting = LeagueEventStore.Status(id)) is not { Discarded: 1, Phase: LeagueEventPhase.Waiting })
        {
            Check(waiting?.Phase != LeagueEventPhase.Error, waiting?.Error ?? "the first fixture could not be discarded");
            await Task.Delay(30, token);
        }
        LeagueEventStore.Pause(id);
        await first;
        Check(waiting.Completed == 0 && waiting.ActiveIndex == 1 && waiting.LastFileIssue?.Contains("fixture storage error") == true,
            "a storage failure advances the fixture and leaves a visible error without a completed result");
        Check(!Directory.Exists(LeagueEventStore.MatchPath(id) + ".work"), "the discarded game leaves no work directory");
        Check(!Directory.EnumerateDirectories(waiting.Archive!, "game-*").Any(), "the partial fixture files were removed");

        LeagueEventStore.Resume(id);
        await LocalLeagueRun.RunAsync(id, token, new FixedClock(waiting.Slot));
        Check(LeagueEventStore.Status(id) is { Phase: LeagueEventPhase.Finished, Completed: 1, Discarded: 1 } finished &&
              finished.LastFileIssue == waiting.LastFileIssue && File.Exists(finished.Results[1].Result.RecordPath),
            "the next fixture completes and the previous error remains visible");
    }

    private static void CheckArchiveFailover(string directory, DateTimeOffset now)
    {
        const string room = "local-league:fixture";
        var primary = Path.Combine(directory, "network");
        var secondary = Path.Combine(directory, "Kifu", "Fixture");
        var settingsPath = Path.Combine(directory, GameRecordStorage.SettingsFileName);
        var settings = new GameRecordStorageSettings(2, new() { [room] = primary });
        void Configure(GameRecordStorageMode mode) => File.WriteAllText(settingsPath,
            System.Text.Json.JsonSerializer.Serialize(settings with { Modes = new() { [room] = mode } }, GameRecordStorage.Json));
        Configure(GameRecordStorageMode.GameOasisWithFallback);
        try
        {
            var records = new LeagueRecordArchive("Fixture", null, now);
            var first = records.Prepare();
            Check(first.StartsWith(primary + Path.DirectorySeparatorChar), "the first game prefers the primary");
            var round = Path.GetFileName(first);
            var local = Path.Combine(secondary, "LocalLeague", round);
            var work = Path.Combine(directory, "fixture-work");
            var game = Path.Combine(work, "game-0052-fixture");
            Directory.CreateDirectory(game);
            var record = Path.Combine(game, "record.json");
            File.WriteAllText(record, "fixture record");
            Directory.CreateDirectory(Path.Combine(work, "engine-options"));
            File.WriteAllText(Path.Combine(work, "engine-options", "fixture.json"), "{}");

            // A file where the final directory should be makes publication fail after a successful probe.
            var collision = Path.Combine(first, Path.GetFileName(game));
            File.WriteAllText(collision, "existing record");
            var published = records.Publish(game, record);
            Check(published == Path.Combine(local, Path.GetFileName(game), "record.json") &&
                File.ReadAllText(published) == "fixture record" && File.ReadAllText(collision) == "existing record" &&
                File.Exists(Path.Combine(local, "engine-options", "fixture.json")),
                "a failed final move preserves the existing file and publishes the same game and its sidecars locally");
            Check(GameRecordStorage.LastUsedDirectory(room) == secondary, "the report follows the actual save");

            var remote = Path.Combine(directory, "network-offline");
            Directory.Move(primary, remote);
            File.WriteAllText(primary, "unavailable");
            Check(new LeagueRecordArchive("Fixture", first, now).Prepare() == local &&
                records.SaveSummary(new { test = true }) == local && File.Exists(Path.Combine(local, "league.json")),
                "the next fixture and the league summary fall back within the same round");
            Configure(GameRecordStorageMode.GameOasis);
            try { records.Prepare(); throw new InvalidOperationException("strict primary mode fell back"); }
            catch (IOException) { }
            File.Delete(primary);
            Directory.Move(remote, primary);
            Configure(GameRecordStorageMode.GameOasisWithFallback);
            var restored = new LeagueRecordArchive("Fixture", local, now);
            Check(restored.Prepare() == first && restored.SaveSummary(new { test = true }) == first,
                "restored primary is selected even when the archive was previously on secondary");
            Check(File.Exists(published) && File.Exists(Path.Combine(first, "league.json")),
                "restoring the primary must preserve the earlier local record");
            if (OperatingSystem.IsWindows())
            {
                using var locked = new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.None);
                Check(LeagueRecordArchive.TryCleanUp(work) is not null,
                    "an inaccessible temporary file must return a cleanup diagnostic instead of stopping the league");
            }
        }
        finally { File.Delete(settingsPath); }
    }

    internal static async Task<LeagueGameResult> PlayFixture(LeagueGameRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        LocalLeague.ReportProgress(request, new LeagueGameProgress(120, 90, 1));
        if (request.First.Options.TryGetValue("fixtureRelease", out var release))
            while (!File.Exists(release)) await Task.Delay(30, token);
        Directory.CreateDirectory(request.RecordDirectory);
        var path = Path.Combine(request.RecordDirectory, "match.txt");
        File.WriteAllText(path, request.First.EntryId + " " + request.Second.EntryId);
        if (request.First.Options.ContainsKey("failRecord"))
        {
            Directory.CreateDirectory(Path.Combine(request.RecordDirectory, "partial"));
            return new(null, null, "fixture storage error", FileOperationFailed: true);
        }
        return new LeagueGameResult(LeagueOutcome.FirstWin, path, null);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
