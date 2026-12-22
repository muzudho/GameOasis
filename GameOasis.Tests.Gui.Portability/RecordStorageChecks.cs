namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::GameOasis.Shared.GameRecords;
using OasisGo.Connectors.Cgos.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application.GoApps.Formal.OnlineMatch.Cgos.Watching;
using KifuwarabeGo2026.GameOasis.Gui.Sgf;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.Reference.PlayRoomGui.Go.Windows;

internal static class RecordStorageChecks
{
    public static void Run()
    {
        const string room = "connector-record-folder:renju:default";
        const string envKey = "GAMEOASIS_DATA_DIRECTORY";
        var previous = Environment.GetEnvironmentVariable(envKey);
        var temporary = Directory.CreateTempSubdirectory("oasis-record-service-");
        var root = Path.Combine(temporary.FullName, "Kifu");
        var primary = Path.Combine(root, "Renju");
        var fallback = Path.Combine(temporary.FullName, "PlayRoom");
        var settingsFile = Path.Combine(temporary.FullName, GameRecordStorage.SettingsFileName);
        void Write(GameRecordStorageSettings settings) =>
            File.WriteAllText(settingsFile, JsonSerializer.Serialize(settings, GameRecordStorage.Json));
        void Require(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        try
        {
            Environment.SetEnvironmentVariable(envKey, temporary.FullName);
            Require(GameRecordStorage.Read(room, "Renju").Candidates(fallback).SequenceEqual([fallback]),
                "Missing settings must preserve the play room's own directory.");
            var settings = new GameRecordStorageSettings(2, new(), root);
            Write(settings);
            var usable = GameRecordStorage.Read(room, "Renju");
            Require(usable.Candidates(fallback).SequenceEqual([primary, fallback]), "NAS goes before the play room.");
            Require(usable.TryUsePrimary(out var selected) && selected == primary && !Directory.EnumerateFiles(primary).Any(),
                "Probe the game directory without leaving a file.");
            GameRecordStorage.ReportUsedDirectory(room, selected);
            Require(GameRecordStorage.LastUsedDirectory(room) == primary, "Show the directory reported by a writer.");
            Write(settings with { Folders = new() { [room] = settingsFile } });
            Require(!GameRecordStorage.Read(room, "Renju").TryUsePrimary(out _), "Unavailable primary falls back to the play room.");
            Write(settings with
            {
                Folders = new() { [room] = settingsFile },
                Modes = new() { [room] = GameRecordStorageMode.GameOasis },
            });
            var strict = GameRecordStorage.Read(room, "Renju");
            Require(strict.Candidates(fallback).SequenceEqual([settingsFile]), "Strict mode must exclude the play-room folder.");
            try
            {
                strict.TryUsePrimary(out _);
                throw new InvalidOperationException("Strict mode accepted an unwritable directory.");
            }
            catch (IOException) { }
            Write(settings with { Modes = new() { [room] = GameRecordStorageMode.PlayRoom } });
            Require(GameRecordStorage.Read(room, "Renju").Candidates(fallback).SequenceEqual([fallback]),
                "The play room can opt out of the shared destination.");

            var cgosFolder = Path.Combine(root, "CGOS");
            var localFolder = Path.Combine(root, "GoLocal");
            Write(settings with { Folders = new() { [CgosRecordSaver.StorageId] = cgosFolder, ["builtin.oasis-go.local-match"] = localFolder } });
            var server = new CgosConnectionProfile("Fixture", "fixture.invalid", 6809, "1", "");
            var observation = new CgosGameObservation();
            var saver = new CgosRecordSaver();
            observation.ProcessLogLine("[CGOS] > setup 123 9 7.0 300000 WhitePlayer BlackPlayer");
            var snapshotPath = Path.Combine(temporary.FullName, "watch.json");
            CgosWatchSnapshot.Capture(observation).Write(snapshotPath);
            Require(CgosWatchSnapshot.Read(snapshotPath).MoveCount == 0, "CGOS viewer begins at the new game position.");
            observation.ProcessLogLine("[CGOS] > play black D4 290000");
            CgosWatchSnapshot.Capture(observation).Write(snapshotPath);
            var live = CgosWatchSnapshot.Read(snapshotPath);
            var external = GoStdioSession.CreateReview(SgfGameRecordConverter.FromSgf(live.Sgf));
            external.SeekReview(int.MaxValue);
            Require(live.MoveCount == 1 && !live.Finished && external.CaptureDisplay().Board.GetStone(3, 5) == GoStone.Black,
                "The external CGOS display receives each live move before the result.");
            var interrupted = saver.SaveInterrupted(server, observation, true, fallback);
            Require(interrupted?.Path is { } interruptedPath && File.Exists(interruptedPath) && Path.GetDirectoryName(interruptedPath) == cgosFolder,
                "Interrupted CGOS games use the CGOS-specific record storage service.");
            observation.ProcessLogLine("[CGOS] > gameover B+R");
            CgosWatchSnapshot.Capture(observation).Write(snapshotPath);
            Require(CgosWatchSnapshot.Read(snapshotPath) is { Finished: true, Result: "B+R", MoveCount: 1 },
                "The external CGOS display receives the result without requiring a new connection.");
            var completed = saver.SaveFinished(server, observation, true, fallback, practice: false);
            Require(completed?.Path is { } completedPath && File.Exists(completedPath) && Path.GetDirectoryName(completedPath) == cgosFolder,
                "Completed CGOS games use the connector's archive.");
            Require(saver.SaveFinished(server, observation, true, fallback, practice: false) is null,
                "Repeated observations of the same result do not save again.");
            saver.ResetRegular();
            Require(saver.SaveFinished(server, observation, true, fallback, practice: false)?.Path == completed?.Path,
                "The user can explicitly save the result again.");
            Require(GameRecordStorage.LastUsedDirectory(CgosRecordSaver.StorageId) == cgosFolder && !Directory.Exists(localFolder),
                "CGOS saves report the correct service and leave local match storage independent.");
            Console.WriteLine("PASS record storage: per-game routing, override, fallback, strict mode, opt-out and report.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(envKey, previous);
            temporary.Delete(recursive: true);
        }
    }
}
