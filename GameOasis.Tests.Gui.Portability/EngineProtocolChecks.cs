namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.EngineSelector;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using OasisGo.Connectors.Cgos.Application;

internal static class EngineProtocolChecks
{
    public static async Task Run()
    {
        var directory = Directory.CreateTempSubdirectory("game-oasis-protocol-").FullName;
        var marker = Path.Combine(directory, "launched.txt");
        var dataDirectory = Environment.GetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable);
        Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, directory);
        try
        {
            var observation = new KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Watching.CgosGameObservation();
            observation.ProcessLogLine(OasisGo.Connectors.Cgos.Protocol.Observability.CgosNotificationJsonLines.Format(
                new OasisGo.Connectors.Cgos.Protocol.Observability.CgosEngineOptionsNotification("fixture", 1, "black",
                    new Dictionary<string, string> { ["random-move"] = "true", ["Password"] = "123" })));
            observation.ProcessLogLine(OasisGo.Connectors.Cgos.Protocol.Observability.CgosNotificationJsonLines.Format(
                new OasisGo.Connectors.Cgos.Protocol.Observability.CgosSetupNotification("fixture", 1, 9, 7, 60000, "White", "Black", [])));
            Check(observation.CreateGameRecord().GameComment == "EngineOptions v1 black: random-move=true", "CGOS captures known side only and ignores private options");
            observation.ProcessLogLine(OasisGo.Connectors.Cgos.Protocol.Observability.CgosNotificationJsonLines.Format(
                new OasisGo.Connectors.Cgos.Protocol.Observability.CgosSetupNotification("fixture", 2, 9, 7, 60000, "White", "Black", [])));
            Check(observation.CreateGameRecord().GameComment.Length == 0, "The next CGOS game cannot reuse a previous game's options");
            var confirmed = MakeProfile("confirmed", "gtp");
            var failure = MakeProfile("failure", "usi");
            var unknown = MakeProfile("unknown", "unknown");
            var fingerprint = confirmed.GetLaunchConfiguration().GetFingerprint()!;
            var catalogJson = GtpEngineCatalogDocumentCodec.Serialize([failure, unknown, confirmed], directory);
            var oldProfiles = GtpEngineCatalogDocumentCodec.Deserialize(catalogJson, directory).Profiles;
            Check(oldProfiles.All(profile => profile.GetConfirmedProtocols().Count == 0), "Existing catalog entries begin unverified");

            EngineProtocolCheckResult verified;
            using (var inbox = new EngineLaunchInbox(directory))
            {
                verified = await CgosEngineProtocol.CheckAsync(confirmed.GetLaunchConfiguration());
                var notices = inbox.ReadPending();
                Check(notices.Count == 2 && notices[0].Id == notices[1].Id &&
                    notices[0].Phase == EngineLaunchPhase.Starting && notices[1].Phase == EngineLaunchPhase.Started &&
                    notices[1].Executable == confirmed.GetLaunchConfiguration().ResolveExecutable(),
                    "Engine launch notifications report both the request and actual process start without arguments");
                Check(inbox.ReadPending().Count == 0, "Engine launch notifications are consumed once");
                using (EngineLaunchNotifications.Begin("missing-engine.exe")) { }
                var failureNotices = inbox.ReadPending();
                Check(failureNotices.Count == 2 && failureNotices[1].Phase == EngineLaunchPhase.Failed,
                    "An unsuccessful engine launch produces a failure notification");
            }
            Check(verified.Confirmed && File.ReadAllLines(marker).Single() == directory, "Probe uses the selected engine, arguments and working directory");
            confirmed.VerifiedEngineProtocols = new() { [CgosEngineProtocol.Id] = fingerprint };
            var profiles = GtpEngineCatalogDocumentCodec.Deserialize(
                GtpEngineCatalogDocumentCodec.Serialize([failure, unknown, confirmed], directory), directory).Profiles;
            Check(profiles[2].GetConfirmedProtocols().SequenceEqual(new[] { "gtp" }), "Confirmed GTP survives a catalog round trip");

            var session = new GoAppSession();
            session.SetGtpEngineProfiles(profiles);
            session.SetEntryProfiles(profiles.Select(profile => new EntryProfile
            {
                Id = profile.Id, EngineProfileId = profile.Id, Kind = EntryProfileKind.Computer
            }).ToArray());
            session.OpenCgosPlayerSelectionDialog(GoStone.Black);
            session.OpenCgosGtpEngineSelectionDialog(GoStone.Black);
            Check(session.GetEngineSelector().Entries.First().Id == "confirmed" &&
                session.EntryProfiles[session.PlayerSelectionOrder[0]].Id == "confirmed", "CGOS puts verified engines first in both selectors");
            Check(File.ReadAllLines(marker).Length == 1, "Opening either selector launches no processes");

            var failureLaunch = failure.GetLaunchConfiguration();
            var rejected = await CgosEngineProtocol.CheckAsync(failureLaunch);
            Check(!rejected.Confirmed, "USI-only output does not count as GTP");
            session.RecordCgosEngineProtocol(failureLaunch.GetFingerprint()!, rejected);
            var choices = session.GetEngineSelector().Entries;
            Check(choices.Last().Id == "failure" && choices.Last().CanSelect, "A failed engine stays selectable at the bottom");
            var failedCatalogIndex = session.GetEngineCatalogIndex(choices.Count - 1);
            session.SelectGtpEngineDialogItem(failedCatalogIndex);
            Check(session.GetEngineSelector().Selected?.Id == "failure" &&
                session.GetEngineSelector().IsEnabled(EngineSelectorCommand.CheckProtocol), "Sorted selection still targets the correct engine");
            session.RecordCgosEngineProtocol(failureLaunch.GetFingerprint()!, verified);
            Check(session.GetEngineSelector().Selected?.Id == "failure" &&
                session.GetEngineSelector().Entries.First().Id == "failure", "Successful retry promotes the selected engine");

            var changed = profiles[2].Clone();
            changed.Arguments += " --new";
            Check(changed.GetConfirmedProtocols().Count == 0, "Changing launch arguments expires the saved result");
            foreach (var protocol in new[] { EngineProtocolProbe.Usi, EngineProtocolProbe.Uci, EngineProtocolProbe.Renju })
            {
                var registration = MakeProfile(protocol, protocol);
                var launch = registration.GetLaunchConfiguration();
                var key = launch.GetFingerprint()!;
                Check((await EngineProtocolProbe.CheckAsync(launch, protocol)).Confirmed, $"{protocol} uses its own handshake");
                EngineProtocolConfirmations.Record(protocol, key);
                Check(EngineProtocolConfirmations.GetVerifiedProtocols(registration)?[protocol] == key,
                    $"{protocol} confirmation is readable without changing the engine registration");
                Check(!EngineProtocolConfirmations.Contains(protocol, (launch with { Arguments = launch.Arguments + " --new" }).GetFingerprint()),
                    $"{protocol} confirmation expires with the launch configuration");
            }
            Check(File.Exists(marker + ".renju-quit"), "Renju exits using its JSON quit command");
            EngineProtocolConfirmations.Record(EngineProtocolProbe.Gtp, fingerprint);
            EngineProtocolConfirmations.Record("fixture-protocol", fingerprint);
            Check(EngineProtocolConfirmations.GetVerifiedProtocols(confirmed)?["fixture-protocol"] == fingerprint,
                "A protocol supplied by a new play room can persist confirmation without a built-in identifier.");
            var cached = confirmed.Clone();
            cached.VerifiedEngineProtocols = null;
            session.SetGtpEngineProfiles([unknown, cached]);
            session.RefreshCgosEngineChoices();
            Check(session.GetEngineSelector().Entries.First().Id == cached.Id, "CGOS uses GTP confirmation saved by another app");
            var silent = MakeProfile("silent", "silent").GetLaunchConfiguration();
            var timedOut = await EngineProtocolProbe.CheckAsync(silent, EngineProtocolProbe.Usi,
                TimeSpan.FromMilliseconds(250), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            Check(!timedOut.Confirmed && timedOut.Message.Contains("タイムアウト"), "A batch can cap a slow handshake");

            File.Delete(marker + ".silent");
            using var cancellation = new CancellationTokenSource();
            var pending = EngineProtocolProbe.CheckAsync(silent, EngineProtocolProbe.Usi, cancellation.Token);
            try
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (!File.Exists(marker + ".silent")) await Task.Delay(25, deadline.Token);
            }
            finally { cancellation.Cancel(); }
            try
            {
                await pending.WaitAsync(TimeSpan.FromSeconds(5));
                throw new InvalidOperationException("Canceling a slow probe must cancel the task");
            }
            catch (OperationCanceledException) when (pending.IsCanceled) { }
            Console.WriteLine("PASS: shared protocol checks, persistence, CGOS ordering, timeout and cancellation.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(LobbyDataDirectory.EnvironmentVariable, dataDirectory);
            Directory.Delete(directory, recursive: true);
        }

        GtpEngineProfile MakeProfile(string id, string reply) => new()
        {
            Id = id, DisplayName = id, ExecutablePath = typeof(EngineProtocolChecks).Assembly.Location,
            WorkingDirectoryStr = directory, Arguments = $"--engine-protocol-fixture \"{marker}\" {reply}"
        };
    }

    public static int Fixture(string marker, string reply)
    {
        File.AppendAllLines(marker, [Environment.CurrentDirectory]);
        var command = Console.ReadLine();
        if (reply == "silent")
        {
            File.WriteAllText(marker + ".silent", "");
            Thread.Sleep(Timeout.Infinite);
        }
        var response = (command, reply) switch
        {
            ("protocol_version", "gtp") => "= 2",
            ("protocol_version", "usi") => "usiok",
            ("usi", "usi") => "usiok",
            ("uci", "uci") => "uciok",
            ("""{"type":"hello","protocol":"renju-json-v1"}""", "renju-json-v1") =>
                """{"type":"ready","protocol":"renju-json-v1"}""",
            _ => "",
        };
        Console.WriteLine(response);
        Console.Out.Flush();
        if (reply == "renju-json-v1" && Console.ReadLine() == """{"type":"quit"}""")
            File.WriteAllText(marker + ".renju-quit", "");
        return 0;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
