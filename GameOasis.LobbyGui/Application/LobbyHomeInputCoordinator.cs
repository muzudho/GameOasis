namespace KifuwarabeGo2026.LobbyGui.Application;

/// <summary>Homeの意味上のヒット対象を、Lobby遷移または外側で実行する操作Intentへ変換します。</summary>
public sealed class LobbyHomeInputCoordinator
{
    private readonly LobbyNavigationController _navigation;
    private IReadOnlyList<LobbyHomeItem> _catalog;
    private readonly IReadOnlyList<LobbyHomeHint> _hints;
    public int PageIndex { get; private set; }
    public LobbyHomePresentation Home => LobbyHomePresenter.Create(PageIndex, _catalog, _hints);

    public LobbyHomeInputCoordinator(LobbyNavigationController navigation, IReadOnlyList<LobbyHomeItem>? catalog = null, IReadOnlyList<LobbyHomeHint>? hints = null)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        _catalog = (catalog ?? []).ToArray();
        _hints = (hints ?? []).ToArray();
    }

    public void SetCatalog(IReadOnlyList<LobbyHomeItem> catalog)
    {
        _catalog = catalog.ToArray();
        PageIndex = Math.Clamp(PageIndex, 0, Home.PageCount - 1);
    }

    public string CurrentPage => _navigation.CurrentPage;

    public void OpenHome() => _navigation.OpenHome();

    public bool ChangePage(int direction)
    {
        if (CurrentPage != LobbyPage.Home) return false;
        var next = Math.Clamp(PageIndex + Math.Sign(direction), 0, Home.PageCount - 1);
        if (next == PageIndex) return false;
        PageIndex = next;
        return true;
    }

    public bool TryOpenCasualApp(int appIndex) => _navigation.TryOpenCasualApp(appIndex);
    public bool TryOpenCasualApp(string pageId) => _navigation.TryOpenCasualApp(pageId);
    public LobbyCasualAppPresentation? CurrentCasualPage => _navigation.CurrentCasualPage;

    public string Activate(string target)
    {
        if (_navigation.CurrentPage != LobbyPage.Home)
            return LobbyHomeAction.None;

        switch (target)
        {
            case LobbyHomeTarget.LocalApplication: return _catalog.Any(item=>item.Target==target) ? LobbyHomeAction.OpenLocalApplication : LobbyHomeAction.None;
            case LobbyHomeTarget.RegisterLocalApplication: return LobbyHomeAction.RegisterLocalApplication;
            case LobbyHomeTarget.Connections: return _catalog.Any(item => item.Target == target) ? LobbyHomeAction.OpenConnections : LobbyHomeAction.None;
            case LobbyHomeTarget.AnotherLobby: return _catalog.Any(item => item.Target == target) ? LobbyHomeAction.OpenAnotherLobby : LobbyHomeAction.None;
            case LobbyHomeTarget.Connector:
                return _catalog.Any(item => item.Target == target) ? LobbyHomeAction.OpenConnector : LobbyHomeAction.None;
            case LobbyHomeTarget.EngineProfiles:
                return LobbyHomeAction.ManageEngineProfiles;
            case LobbyHomeTarget.EntryProfiles:
                return LobbyHomeAction.ManageEntryProfiles;
            case LobbyHomeTarget.GamePlatform:
                _navigation.OpenGameOasis();
                return LobbyHomeAction.OpenGameOasis;
            default:
                var item = _catalog.FirstOrDefault(item => item.Target == target);
                if (item?.ActionId is not { Length: > 0 } action) return LobbyHomeAction.None;
                if (item.PageId is { } pageId && !_navigation.TryOpenCasualApp(pageId)) return LobbyHomeAction.None;
                return action;
        }
    }
}

public static class LobbyHomeAction
{
    public const string None = "";
    public const string ManageEngineProfiles = "ManageEngineProfiles";
    public const string ManageEntryProfiles = "ManageEntryProfiles";
    public const string OpenGameOasis = "OpenGameOasis";
    public const string OpenConnector = "OpenConnector";
    public const string OpenConnections = "OpenConnections";
    public const string OpenAnotherLobby = "OpenAnotherLobby";
    public const string OpenLocalApplication = "OpenLocalApplication";
    public const string RegisterLocalApplication = "RegisterLocalApplication";
}