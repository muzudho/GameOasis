namespace KifuwarabeGo2026.GameOasis.Gui;

using System.Linq;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using global::GameOasis.Shared.LocalApplications;

/// <summary>Compatibility for installed version-1 manifests and reservations predating league metadata.</summary>
internal static class LegacyLocalLeagueGames
{
    private static readonly LocalLeagueGameDefinition[] Definitions =
    [
        .. PlayRoomHostRegistry.ReadBundledLeagueServices().Select(service =>
            service.Game with { ProvidesEngineProtocolCheck = false }),
        new("Shogi", "将棋", "usi", "先手", "後手", 15),
        new("Renju", "連珠", "renju-json-v1", "黒", "白", 30, "renju-json-v1"),
        new("Chess", "チェス", "uci", "白", "黒", 45),
    ];

    internal static LocalLeagueGameDefinition? Find(string? key) => Definitions.FirstOrDefault(game => game.GameKey == key);
}
