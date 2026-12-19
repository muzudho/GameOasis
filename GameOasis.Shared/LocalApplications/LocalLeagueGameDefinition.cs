namespace GameOasis.Shared.LocalApplications;

using GameOasis.Shared.EngineSelector;

/// <summary>Competition metadata for an application implementing the local league match command.</summary>
public sealed record LocalLeagueGameDefinition(string GameKey, string DisplayName, string EngineProtocol,
    string FirstPlayer, string SecondPlayer, int? HourlyStartMinute = null, string? ProtocolLabel = null,
    bool ProvidesEngineProtocolCheck = false)
{
    public static bool IsValidGameKey(string? key) => key is { Length: > 0 and <= 80 } && key.All(char.IsAsciiLetterOrDigit);

    internal bool IsValid => IsValidGameKey(GameKey) && IsLabel(DisplayName) &&
        LocalApplicationEngineProtocolService.IsValidProtocolId(EngineProtocol) &&
        (ProvidesEngineProtocolCheck || EngineProtocolProbe.Protocols.Contains(EngineProtocol, StringComparer.Ordinal)) &&
        IsLabel(FirstPlayer) && IsLabel(SecondPlayer) &&
        (HourlyStartMinute is null or >= 0 and <= 59) &&
        (ProtocolLabel is null || IsLabel(ProtocolLabel));

    private static bool IsLabel(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value.Length <= 120 && !value.Any(char.IsControl);
}
