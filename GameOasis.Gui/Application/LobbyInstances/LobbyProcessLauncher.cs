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
    public static ProcessStartInfo CreateStartInfo(string directory, string executable, string entryAssembly)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) info.ArgumentList.Add(entryAssembly);
        info.ArgumentList.Add("--data-directory"); info.ArgumentList.Add(Path.GetFullPath(directory));
        info.Environment[LobbyDataDirectory.EnvironmentVariable] = Path.GetFullPath(directory);
        // This is an independent lobby, not a child connector tied to this window's lifetime.
        return info;
    }
}
