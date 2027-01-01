namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using KifuwarabeGo2026.GameOasis.Application.Runtime;
using KifuwarabeGo2026.GameOasis.Storage;
using System.Collections.Generic;
using global::GameOasis.Shared.Connectors;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Application.Storage;

public static class LobbyProcessLauncher
{
    public static string StartNewLobby(Func<ICatalogDocumentStore, string, IEngineRegistrationCatalog> loadEngineCatalog,
        IEnumerable<ConnectorProfileFile>? profileFiles = null)
    {
        var directory = LobbyProfileCloner.Create(LobbyDataDirectory.Root, Path.Combine(LobbyDataDirectory.DefaultRoot, "LobbyInstances"), loadEngineCatalog, profileFiles);
        using var process = Process.Start(CreateStartInfo(directory, Environment.ProcessPath!, Assembly.GetEntryAssembly()!.Location))
            ?? throw new IOException("ロビーを起動できませんでした。");
        return directory;
    }
    public static void Restart()
    {
        var executable = Environment.ProcessPath ?? throw new IOException("Game Oasis の実行ファイルが見つかりません。");
        using var process = Process.Start(CreateRestartStartInfo(executable, Assembly.GetEntryAssembly()!.Location))
            ?? throw new IOException("ゲームオアシスを再起動できませんでした。");
    }

    public static ProcessStartInfo CreateRestartStartInfo(string executable, string entryAssembly) =>
        CreateStartInfo(LobbyDataDirectory.IsIsolated ? LobbyDataDirectory.Root : null, executable, entryAssembly);

    public static ProcessStartInfo CreateStartInfo(string? directory, string executable, string entryAssembly)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add(entryAssembly);
        // Supplying the default folder explicitly would isolate connector settings from the main lobby.
        if (directory is not null)
        {
            var root = Path.GetFullPath(directory);
            info.ArgumentList.Add("--data-directory");
            info.ArgumentList.Add(root);
            info.Environment[LobbyDataDirectory.EnvironmentVariable] = root;
        }
        return info;
    }
}
