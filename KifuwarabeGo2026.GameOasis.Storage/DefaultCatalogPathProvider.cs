namespace KifuwarabeGo2026.GameOasis.Storage;

using KifuwarabeGo2026.GameOasis.Application.Storage;
using System;
using System.IO;

public sealed class DefaultCatalogPathProvider : ICatalogPathProvider
{
    public DefaultCatalogPathProvider()
    {
        EngineListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "GtpEngines", "gtp-engine-list.json");
        EntryListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Players", "player-list.json");
        ClientIdentityListPath = Path.Combine(
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root, "Targets", "target-list.json");
    }

    public string EngineListPath { get; }
    public string EntryListPath { get; }
    public string ClientIdentityListPath { get; }

}
