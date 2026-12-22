namespace KifuwarabeGo2026.GameOasis.Gui;

using System.Linq;
using System.IO;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using global::GameOasis.Shared.LocalApplications;

/// <summary>Compatibility for installed version-1 manifests and reservations predating league metadata.</summary>
internal static class LegacyLocalLeagueGames
{
    private static readonly LocalLeagueGameDefinition[] Definitions =
    [
        .. PlayRoomHostRegistry.ReadBundledLeagueServices().Select(service =>
            service.Game with { ProvidesEngineProtocolCheck = false }),
        .. ReadCompatibilityDefinitions(),
    ];

    internal static LocalLeagueGameDefinition? Find(string? key) => Definitions.FirstOrDefault(game => game.GameKey == key);

    private static LocalLeagueGameDefinition[] ReadCompatibilityDefinitions()
    {
        using var stream = typeof(LegacyLocalLeagueGames).Assembly.GetManifestResourceStream("GameOasis.LegacyLocalLeagueGames.json")
            ?? throw new InvalidDataException("Missing legacy league compatibility definitions.");
        return JsonSerializer.Deserialize<LocalLeagueGameDefinition[]>(stream, LocalApplicationRequest.Json)
            ?? throw new InvalidDataException("Invalid legacy league compatibility definitions.");
    }
}
