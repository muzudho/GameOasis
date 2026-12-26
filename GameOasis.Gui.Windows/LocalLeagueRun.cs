namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;

internal static class LocalLeagueRun
{
    private static readonly TimeSpan PauseCheckInterval = TimeSpan.FromMilliseconds(500);

    internal static async Task RunAsync(Guid id, CancellationToken token, TimeProvider? clock = null, SemaphoreSlim? rotation = null)
    {
        clock ??= TimeProvider.System;
        var reservation = LeagueEventStore.Read(id);
        var resume = LeagueEventStore.ReadResume(id);
        var customInterval = resume?.IntervalMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : (TimeSpan?)null;
        var interval = customInterval ?? reservation.Interval;
        var fixedWindow = reservation.RotatingHour && customInterval is null;
        var jitter = customInterval is null ? reservation.Jitter : TimeSpan.Zero;
        var state = LeagueEventStore.Status(id) ??
            new LeagueEventStatus(reservation.RotatingHour
                ? LeagueHourRotation.NextSlot(reservation, TimeZoneInfo.ConvertTime(reservation.CreatedAt, clock.LocalTimeZone))
                : reservation.CreatedAt + reservation.Interval, null, LeagueEventPhase.Queued, 0, 0, null, []);
        var finishedRound = state.Phase == LeagueEventPhase.Finished;
        if (finishedRound)
        {
            if (LeagueEventStore.ReadRepetition(id) is not { } repetition) return;
            var first = NextRoundStart(reservation, state, repetition, resume, clock.GetLocalNow());
            state = state with { Slot = first, NextAt = first, Phase = LeagueEventPhase.Waiting };
        }
        if (resume is not null && state.ResumeId != resume.Id)
        {
            if (resume.FirstDelayMinutes is { } delay && !finishedRound)
            {
                var first = resume.RequestedAt.AddMinutes(delay);
                state = state with { Slot = first, NextAt = first, Phase = LeagueEventPhase.Waiting };
            }
            else if (state.ResumeId is not null && !finishedRound)
            {
                var first = fixedWindow ? LeagueHourRotation.NextSlot(reservation, clock.GetLocalNow())
                    : NextAfter(state.Slot, clock.GetUtcNow(), interval);
                state = state with { Slot = first, NextAt = null, Phase = LeagueEventPhase.Queued };
            }
            state = state with { ResumeId = resume.Id };
        }

        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (!LeagueEventStore.IsCurrent(id, resume?.Id)) return;
            var scheduledAt = state.Slot;
            var due = fixedWindow ? scheduledAt : state.Phase == LeagueEventPhase.Waiting && state.NextAt is { } savedDue
                ? savedDue : WithJitter(scheduledAt, jitter, Random.Shared.NextDouble());
            var now = clock.GetUtcNow();
            if (fixedWindow && due + LeagueHourRotation.Window(reservation) <= now)
                scheduledAt = due = LeagueHourRotation.NextSlot(reservation, clock.GetLocalNow());
            if (!fixedWindow && due < now && (state.Phase != LeagueEventPhase.Waiting || now - due >= interval))
            {
                scheduledAt = NextAfter(scheduledAt, now, interval);
                due = WithJitter(scheduledAt, jitter, Random.Shared.NextDouble());
                if (due <= now)
                {
                    scheduledAt += interval;
                    due = WithJitter(scheduledAt, jitter, Random.Shared.NextDouble());
                }
            }
            state = state with { Slot = scheduledAt, NextAt = due, Phase = LeagueEventPhase.Waiting, Error = null };
            Exception? preparationError = null;
            try { LeagueEventStore.Update(id, state); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { preparationError = error; }
            await WaitUntilAsync(id, resume?.Id, due, clock, token);
            token.ThrowIfCancellationRequested();
            if (!LeagueEventStore.IsCurrent(id, resume?.Id)) return;

            var gate = reservation.RotatingHour ? rotation : null;
            var windowEnd = due + (fixedWindow ? LeagueHourRotation.Window(reservation) : interval);
            if (gate is not null)
            {
                if (!await WaitForRotationAsync(id, resume?.Id, gate, windowEnd, clock, token)) continue;
            }
            try
            {
                token.ThrowIfCancellationRequested();
                if (!LeagueEventStore.IsCurrent(id, resume?.Id)) return;
                if (gate is not null && clock.GetUtcNow() >= windowEnd) continue;

                // Read the saved reservation at dispatch, independently of any editor window.
                reservation = LeagueEventStore.Read(id);
                var schedule = LocalLeague.RoundRobin(reservation.Players, reservation.Reverse).ToArray();
                var processed = state.Completed + state.Discarded;
                var index = (int)(processed % schedule.Length);
                var matchPath = LeagueEventStore.MatchPath(id);
                if (index == 0) state = state with { Archive = null, Results = [] };
                var records = new LeagueRecordArchive(reservation.GameKey, state.Archive, clock.GetLocalNow());
                if (preparationError is null)
                {
                    try
                    {
                        state = state with { Archive = records.Prepare() };
                        state = state with { Phase = LeagueEventPhase.Playing, NextAt = null, ActiveIndex = index, ActiveProgressPath = LocalLeague.ProgressPath(matchPath) };
                        LeagueEventStore.Update(id, state);
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { preparationError = error; }
                }

                var result = preparationError is null
                    ? await PlayAsync(matchPath,
                        PlayRoomHostRegistry.ResolveLeagueExecutable(reservation.GameKey, reservation.Executable),
                        records, schedule[index], index + 1, token, () => LeagueEventStore.IsSystemDiscardRequested(id))
                    : new LeagueGameResult(null, null, preparationError.Message, FileOperationFailed: true);
                state = state with { Results = [.. state.Results, new LeagueCompletedGame(index + 1, result)], ActiveProgressPath = null };
                if (result.Outcome is null && !result.IsDiscarded)
                    state = state with { Phase = LeagueEventPhase.Error, Error = result.Error ?? "対局結果を取得できませんでした。" };
                else
                {
                    var endedAt = clock.GetUtcNow();
                    var completedRound = reservation.RotatingHour && (processed + 1) % schedule.Length == 0;
                    state = state with
                    {
                        Completed = state.Completed + (result.IsDiscarded ? 0 : 1),
                        Discarded = state.Discarded + (result.IsDiscarded ? 1 : 0),
                        LastFileIssue = result.FileOperationFailed ? $"第 {index + 1} 局を破棄 · {result.Error}" : state.LastFileIssue,
                        Phase = completedRound ? LeagueEventPhase.Finished : LeagueEventPhase.Queued,
                        RoundEndedAt = completedRound ? endedAt : null,
                        Slot = NextAfter(scheduledAt, endedAt, interval),
                        NextAt = null,
                        ActiveIndex = (index + 1) % schedule.Length,
                    };
                }
                LeagueEventStore.Update(id, state);
                if (state.Archive is { } archive)
                {
                    try
                    {
                        var savedArchive = records.SaveSummary(new
                        {
                            schemaVersion = 1, game = reservation.GameKey, players = reservation.Players, schedule,
                            completed = state.Results.Where(game => !game.Result.IsDiscarded),
                            discarded = state.Results.Where(game => game.Result.IsDiscarded),
                        });
                        if (savedArchive != archive)
                        {
                            state = state with { Archive = savedArchive };
                            LeagueEventStore.Update(id, state);
                        }
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        var issue = $"リーグ集計の保存エラー · {error.Message}";
                        if (result.FileOperationFailed) issue = state.LastFileIssue + " / " + issue;
                        state = state with { LastFileIssue = issue };
                        LeagueEventStore.Update(id, state);
                    }
                }
                if (state.Phase is LeagueEventPhase.Error or LeagueEventPhase.Finished) return;
            }
            finally { gate?.Release(); }
        }
    }

    internal static DateTimeOffset NextRoundStart(LeagueReservation reservation, LeagueEventStatus state,
        LeagueRepetition repetition, LeagueResume? resume, DateTimeOffset now)
    {
        var earliest = (state.RoundEndedAt ?? repetition.ConfiguredAt).AddMinutes(repetition.DelayMinutes);
        if (resume is { FirstDelayMinutes: { } delay } && resume.Id != state.ResumeId)
        {
            var requestedStart = resume.RequestedAt.AddMinutes(delay);
            if (requestedStart > earliest) earliest = requestedStart;
        }
        if (resume?.IntervalMinutes is not null)
        {
            var first = earliest > state.Slot ? earliest : state.Slot;
            return first > now ? first : now;
        }
        if (state.Slot >= earliest && state.Slot + LeagueHourRotation.Window(reservation) > now) return state.Slot;
        return LeagueHourRotation.NextSlot(reservation, (earliest > now ? earliest : now).ToOffset(now.Offset));
    }

    internal static DateTimeOffset WithJitter(DateTimeOffset slot, TimeSpan jitter, double sample) =>
        slot.AddTicks((long)(jitter.Ticks * (sample * 2 - 1)));

    internal static DateTimeOffset NextAfter(DateTimeOffset previous, DateTimeOffset now, TimeSpan interval)
    {
        var elapsed = now - previous;
        return previous + interval * (elapsed < TimeSpan.Zero ? 1 : (elapsed.Ticks / interval.Ticks) + 1);
    }

    private static async Task WaitUntilAsync(Guid id, Guid? resumeId, DateTimeOffset due, TimeProvider clock, CancellationToken token)
    {
        while (LeagueEventStore.IsCurrent(id, resumeId) && due - clock.GetUtcNow() is { } delay && delay > TimeSpan.Zero)
            await Task.Delay(delay < PauseCheckInterval ? delay : PauseCheckInterval, clock, token);
    }

    private static async Task<bool> WaitForRotationAsync(Guid id, Guid? resumeId, SemaphoreSlim gate, DateTimeOffset end,
        TimeProvider clock, CancellationToken token)
    {
        while (LeagueEventStore.IsCurrent(id, resumeId) && end - clock.GetUtcNow() is { } remaining && remaining > TimeSpan.Zero)
            if (await gate.WaitAsync(remaining < PauseCheckInterval ? remaining : PauseCheckInterval, token)) return true;
        return false;
    }

    private static async Task<LeagueGameResult> PlayAsync(string path, string executable, LeagueRecordArchive records,
        LeagueFixture fixture, int number, CancellationToken token, Func<bool> discardRequested)
    {
        // Play rooms write locally even if the NAS disconnects during the game.
        var work = path + ".work";
        var recordDirectory = Path.Combine(work, $"game-{number:D4}-{Guid.NewGuid():N}");
        LeagueGameResult result;
        try
        {
            try { Directory.CreateDirectory(work); }
            catch (Exception error) when (LeagueRecordArchive.IsStorageError(error))
            { return new(null, null, error.Message, FileOperationFailed: true); }

            result = await DispatchAsync(path, executable, recordDirectory, fixture, token, discardRequested);
            if (!result.IsDiscarded && result.RecordPath is { } recordPath)
            {
                try { result = result with { RecordPath = records.Publish(recordDirectory, recordPath) }; }
                catch (Exception error) when (LeagueRecordArchive.IsStorageError(error))
                {
                    result = result.Outcome is null
                        ? result with { RecordPath = null, Error = result.Error + " / " + error.Message }
                        : new(null, null, error.Message, FileOperationFailed: true);
                }
            }
        }
        finally
        {
            var cleanupError = LeagueRecordArchive.TryCleanUp(work);
            if (cleanupError is not null)
                Trace.TraceWarning("League work folder cleanup failed: {0}: {1}", work, cleanupError);
        }
        return result;
    }

    private static async Task<LeagueGameResult> DispatchAsync(string path, string executable, string recordDirectory,
        LeagueFixture fixture, CancellationToken token, Func<bool> discardRequested)
    {
        var resultPath = LocalLeague.ResultPath(path);
        var stopPath = LocalLeague.StopPath(path);
        try
        {
            try
            {
                LocalLeague.Write(path, new LeagueGameRequest(LeagueGameRequest.Version, Environment.ProcessId,
                    fixture.First, fixture.Second, recordDirectory) { ProgressPath = LocalLeague.ProgressPath(path) });
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return new(null, null, error.Message, FileOperationFailed: true);
            }
            var startInfo = PlayRoomHostRegistry.CreateLeagueMatchStartInfo(executable, path);
            using var worker = Process.Start(startInfo) ?? throw new IOException("対局サービスを起動できませんでした。");
            try { await worker.WaitForExitAsync(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                try { File.WriteAllText(stopPath, ""); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { /* Still wait for and stop the child even if its request file could not be written. */ }
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try { await worker.WaitForExitAsync(deadline.Token); }
                catch (OperationCanceledException)
                {
                    if (!worker.HasExited) worker.Kill(entireProcessTree: true);
                    await worker.WaitForExitAsync();
                }
                if (discardRequested())
                {
                    return new(null, null, "終了操作で対局を破棄しました。") { DiscardedByRequest = true };
                }
                throw;
            }
            var result = ReadGameResult(resultPath, worker.ExitCode);
            if (result.FileOperationFailed && result.Outcome is null)
            {
                return result with { RecordPath = null };
            }
            return result with { FileOperationFailed = false };
        }
        finally
        {
            DeleteTemporary(path);
            DeleteTemporary(resultPath);
            DeleteTemporary(stopPath);
            DeleteTemporary(LocalLeague.ProgressPath(path));
        }
    }

    private static LeagueGameResult ReadGameResult(string resultPath, int exitCode)
    {
        LeagueGameResult result;
        try { result = LocalLeague.Read<LeagueGameResult>(resultPath); }
        catch (FileNotFoundException)
        {
            return new(null, null, $"対局サービスが結果を返さず終了しました（終了コード {exitCode}）。");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(null, null, error.Message, FileOperationFailed: true);
        }
        if (result.Outcome.HasValue && exitCode != 0)
            return new(null, result.RecordPath, "対局サービスが正常終了しませんでした。");
        if (result.Outcome.HasValue && !File.Exists(result.RecordPath))
            return new(null, null, "棋譜が見つかりません。", FileOperationFailed: true);
        return result;
    }

    internal static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
