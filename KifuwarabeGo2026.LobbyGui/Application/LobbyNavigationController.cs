namespace KifuwarabeGo2026.LobbyGui.Application;

/// <summary>開始前Lobby画面のページ遷移を、描画とPlay Room状態から独立して管理します。</summary>
public sealed class LobbyNavigationController(IReadOnlyList<LobbyCasualAppPresentation>? pages = null)
{
    private readonly IReadOnlyList<LobbyCasualAppPresentation> _pages = (pages ?? []).ToArray();

    public string CurrentPage { get; private set; } = LobbyPage.Home;
    public LobbyCasualAppPresentation? CurrentCasualPage => _pages.FirstOrDefault(item => item.Page == CurrentPage);

    public void OpenHome() => CurrentPage = LobbyPage.Home;

    public void OpenGameOasis() => CurrentPage = LobbyPage.GameOasis;

    public bool TryOpenCasualApp(int appIndex) =>
        appIndex >= 0 && appIndex < _pages.Count && TryOpenCasualApp(_pages[appIndex].Page);

    public bool TryOpenCasualApp(string pageId)
    {
        if (!_pages.Any(item => item.Page == pageId)) return false;
        CurrentPage = pageId;
        return true;
    }
}

/// <summary>共通ページのID。ゲーム固有ページは提供元が独自のIDを登録します。</summary>
public static class LobbyPage
{
    public const string Home = "Home";
    public const string GameOasis = "GameOasis";
}
