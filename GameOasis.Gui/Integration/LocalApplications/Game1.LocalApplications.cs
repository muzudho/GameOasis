namespace KifuwarabeGo2026.GameOasis.Gui;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.LobbyGui.Application;
using StationeryUI.Platform;
using KifuwarabeGo2026.GameOasis.Gui.Application;

public partial class Game1
{
    private const string LocalLeagueId = "game-oasis.local-league";
    private const string EventScheduleId = "game-oasis.event-schedule";
    private static LocalApplicationCatalog LocalApplications=>new(Path.Combine(LobbyDataDirectory.Root,"local-applications.local.json"));
    private sealed record LocalApplicationProcess(string Id, Process Process, string? Request);
    private readonly List<LocalApplicationProcess> _localApplicationProcesses = [];
    private IEnumerable<LobbyHomeItem> LocalApplicationMenu()
    {
        var result=new List<LobbyHomeItem>();
        if (OperatingSystem.IsWindows())
        {
            result.Add(new(LobbyHomeTarget.LocalApplication, "ローカルリーグ設定", "参加者と対局間隔を設定", LobbyHomeAccent.Platform, LocalLeagueId));
            result.Add(new(LobbyHomeTarget.LocalApplication, "イベントスケジュール", "実行中のローカルリーグと次回時刻", LobbyHomeAccent.Platform, EventScheduleId));
        }
        try { result.AddRange(LocalApplications.Load().Select(CreateLocalApplicationHomeItem)); }
        catch(Exception error)when(error is not OutOfMemoryException){GuiOperationLog.App("Local application catalog load failed",error.Message);}
        result.Add(new(LobbyHomeTarget.RegisterLocalApplication,"ローカルアプリ登録","外部プレイルームの local-app.json を登録",LobbyHomeAccent.Platform));return result;
    }

    private static LobbyHomeItem CreateLocalApplicationHomeItem(LocalApplicationRegistration app)
    {
        string? badge = null;
        try
        {
            var manifest = LocalApplicationManifest.Read(app.ManifestPath);
            if (manifest.Id == app.Id) badge = manifest.GetLobbyBadge();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            GuiOperationLog.App("Local application lobby metadata unavailable", app.Id);
        }
        return new(LobbyHomeTarget.LocalApplication, app.Title, app.Caption, LobbyHomeAccent.Formal, app.Id)
        { Badge = badge };
    }
    private void RegisterLocalApplication()
    {
        var path=_fileDialogService.OpenFile(new OpenFileDialogOptions{Title="Register local application manifest",Filters=[new FileDialogFilter("Local application definition",["local-app.json"])],CheckFileExists=true});
        if(path is null)return;
        try{var entry=LocalApplications.Register(path);RefreshConnectorRegistration();GuiOperationLog.User("Registered local application",entry.Id);}
        catch(Exception error)when(error is not OutOfMemoryException){ShowMessage(error.Message,"ローカルアプリ登録");}
    }
    private void OpenLocalApplication(string id)
    {
        string? requestPath=null;
        try
        {
            PruneLocalApplications();
            if (id != LocalLeagueId && _localApplicationProcesses.Any(instance => instance.Id == id))
            {
                ShowMessage("このアプリは既に起動しています。アプリのウィンドウで操作してください。", "ローカルアプリ");
                return;
            }
            if (id == EventScheduleId)
            {
                var monitor = Process.Start(BuiltInStartInfo("--event-schedule")) ?? throw new IOException("アプリを起動できませんでした。");
                _localApplicationProcesses.Add(new(id, monitor, null));
                GuiOperationLog.User("Started local application", id);
                return;
            }
            var registration=id==LocalLeagueId?null:LocalApplications.Load().First(r=>r.Id==id);
            var manifest=registration is null?null:LocalApplicationManifest.Read(registration.ManifestPath);
            if(manifest is not null && manifest.Id!=registration!.Id)throw new InvalidDataException("アプリ定義の ID が変わっています。再登録してください。");
            var requestId=Guid.NewGuid().ToString("N");
            var participation = _lobbyGuiController.CaptureParticipationCatalogs();
            var engines = participation.Engines.Select(engine =>
            {
                var launch = engine.GetLaunchConfiguration();
                var fingerprint = launch.GetFingerprint();
                var protocols = EngineProtocolConfirmations.GetVerifiedProtocols(engine, fingerprint)?
                    .Where(pair => pair.Value == fingerprint).Select(pair => pair.Key).ToArray() ?? [];
                var executable = launch.ResolveExecutable() ?? (launch.Executable is "" or "random"
                    ? launch.Executable : Path.GetFullPath(launch.Executable, AppContext.BaseDirectory));
                var directory = string.IsNullOrWhiteSpace(launch.Directory)
                    ? Path.GetDirectoryName(executable) : Path.GetFullPath(launch.Directory, AppContext.BaseDirectory);
                return new LocalApplicationEngine(engine.Id, engine.DisplayName, executable, engine.Arguments, directory, protocols)
                { LaunchFingerprint = fingerprint };
            }).ToArray();
            var entries = participation.Entries.Where(e => e.Kind == EntryProfileKind.Computer)
                .Select(e => new LocalApplicationEntry(e.Id, e.DisplayName, e.EngineProfileId, new Dictionary<string, string>(e.EngineOptions))
                { OptionsPreset = e.OptionPreset?.DisplayLabel, LegacyLeagueEntryId = e.LegacyLeagueEntryId }).ToArray();
            var request=new LocalApplicationRequest(1,requestId,engines,entries)
            {
                HumanEntries = participation.Entries.Where(e => e.Kind == EntryProfileKind.Human)
                    .Select(e => new LocalApplicationHumanEntry(e.Id, e.DisplayName)).ToArray(),
            };
            var directory=Path.Combine(LobbyDataDirectory.Root,"LocalApplications","Sessions",LobbyDataDirectory.InstanceId);Directory.CreateDirectory(directory);
            requestPath=Path.Combine(directory,requestId+".local.json");File.WriteAllText(requestPath,JsonSerializer.Serialize(request,LocalApplicationRequest.Json));
            var start = manifest is null ? BuiltInStartInfo("--local-league", requestPath) : manifest.StartInfo(registration!.ManifestPath, requestPath);
            var process=Process.Start(start)??throw new IOException("アプリを起動できませんでした。");
            var launchedRequest = requestPath;
            _localApplicationProcesses.Add(new(id, process, launchedRequest));
            process.Exited += (_, _) => DeleteLocalApplicationRequest(launchedRequest);
            requestPath = null;
            process.EnableRaisingEvents = true;
            GuiOperationLog.User("Started local application",id);
        }
        catch(Exception error)when(error is not OutOfMemoryException)
        {if(requestPath is not null && File.Exists(requestPath))File.Delete(requestPath);ShowMessage(error.Message,"ローカルアプリ起動");}
    }
    private static ProcessStartInfo BuiltInStartInfo(params string[] arguments)
    {
        var executable = Environment.ProcessPath ?? throw new IOException("Game Oasis の実行ファイルが見つかりません。");
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(System.Reflection.Assembly.GetEntryAssembly()!.Location);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return start;
    }

    private void PruneLocalApplications()
    {
        for (var i = _localApplicationProcesses.Count - 1; i >= 0; i--)
        {
            var instance = _localApplicationProcesses[i];
            if (!instance.Process.HasExited) continue;
            DeleteLocalApplicationRequest(instance.Request);
            instance.Process.Dispose();
            _localApplicationProcesses.RemoveAt(i);
        }
    }

    private static void DeleteLocalApplicationRequest(string? request)
    {
        if (request is null) return;
        try { File.Delete(request); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void DisposeLocalApplicationHandles()
    {
        // Closing the lobby leaves independent local applications running.
        PruneLocalApplications();
        foreach (var instance in _localApplicationProcesses) instance.Process.Dispose();
        _localApplicationProcesses.Clear();
    }
}
