namespace KifuwarabeGo2026.LobbyGui.Application;

public sealed record LobbyCasualAppPresentation(
    string Page,
    string Title,
    string Caption,
    string Breadcrumb,
    LobbyCasualAppContent Content,
    string? StatusMessage,
    string? Description);

public enum LobbyCasualAppContent
{
    ProviderSelection,
    ComingSoon,
}
