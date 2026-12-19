namespace KifuwarabeGo2026.LobbyGui.Application;

/// <summary>Casual Appページの表示内容と、互換Hostへ委譲する画面種別を構成します。</summary>
public static partial class LobbyCasualAppPresenter
{
    static partial void AddBundledPresentations(List<LobbyCasualAppPresentation> presentations);

    public static IReadOnlyList<LobbyCasualAppPresentation> Catalog { get; } = CreateCatalog();

    private static IReadOnlyList<LobbyCasualAppPresentation> CreateCatalog()
    {
        var presentations = new List<LobbyCasualAppPresentation>();
        AddBundledPresentations(presentations);
        return presentations.AsReadOnly();
    }

    public static LobbyCasualAppPresentation? Create(LobbyPage page) => Catalog.FirstOrDefault(item => item.Page == page);
}

public sealed record LobbyCasualAppPresentation(
    LobbyPage Page,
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
