namespace KifuwarabeGo2026.GameOasis.Storage;

using KifuwarabeGo2026.GameOasis.Application.Storage;
using System;
using System.IO;

public sealed class DefaultCatalogPathProvider : ICatalogPathProvider
{
    private readonly string _baseDirectory;

    public DefaultCatalogPathProvider(string? baseDirectory = null)
    {
        _baseDirectory = baseDirectory ?? AppContext.BaseDirectory;
        GtpEngineListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "GtpEngines", "gtp-engine-list.json");
        EntryListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Players", "player-list.json");
        ClientIdentityListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Targets", "target-list.json");
    }

    public string GtpEngineListPath { get; }
    public string EntryListPath { get; }
    public string ClientIdentityListPath { get; }

    public string? FindDevelopmentGtpEngineListPath()
    {
        if (KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated) return null;
        var directory = new DirectoryInfo(_baseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "KifuwarabeGo2026.slnx")))
            {
                var path = Path.Combine(directory.FullName, "OasisGo", "Compatibility", "GameOasis.Gui",
                    "Content", "GtpEngines", "gtp-engine-list.json");
                return File.Exists(path) ? path : null;
            }
            directory = directory.Parent;
        }
        return null;
    }
}
