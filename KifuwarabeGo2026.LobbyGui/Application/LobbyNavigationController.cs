namespace KifuwarabeGo2026.LobbyGui.Application;

/// <summary>開始前Lobby画面のページ遷移を、描画とPlay Room状態から独立して管理します。</summary>
public sealed class LobbyNavigationController
{
    public LobbyPage CurrentPage { get; private set; } = LobbyPage.Home;

    public void OpenHome() => CurrentPage = LobbyPage.Home;

    public void OpenGameOasis() => CurrentPage = LobbyPage.GameOasis;

    public bool TryOpenCasualApp(int appIndex)
    {
        if (appIndex < 0 || appIndex >= LobbyCasualAppPresenter.Catalog.Count) return false;
        CurrentPage = LobbyCasualAppPresenter.Catalog[appIndex].Page;
        return true;
    }
}

/// <summary>Play Room開始前にLobbyが所有するトップレベルページです。</summary>
public enum LobbyPage
{
    Home,
    GameOasis,
    CaptureGame,
    Tsumego,
    NextMove,
}
