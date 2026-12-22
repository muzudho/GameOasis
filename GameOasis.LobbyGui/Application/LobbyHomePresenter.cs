namespace KifuwarabeGo2026.LobbyGui.Application;

/// <summary>Lobby Homeの文言と意味上の強調を、描画フレームワークに依存せず構成します。</summary>
public static class LobbyHomePresenter
{
    public const int PageSize = 4;

    private static readonly LobbyHomeItem[] CommonItems =
    [
        new(LobbyHomeTarget.EngineProfiles, "エンジン登録", "REGISTER ENGINES", LobbyHomeAccent.Engine),
        new(LobbyHomeTarget.EntryProfiles, "エントリー登録", "REGISTER ENTRIES", LobbyHomeAccent.Entry),
    ];

    private static readonly LobbyHomeHint[] CommonHints =
    [
        new(LobbyHomeTarget.EntrySettings, "ENTRY SETTINGS とは？", ["エンジンを登録し、", "対局へ参加させる候補を準備します！"], LobbyHomeAccent.Engine),
        new(LobbyHomeTarget.CasualApps, "CASUAL APPS とは？", ["独自実装で", "機能追加を進めます！"], LobbyHomeAccent.Casual),
        new(LobbyHomeTarget.GamePlatform, "GAME PLATFORM とは？", ["Replaceable play-spaces connect through Game Oasis."], LobbyHomeAccent.Platform),
        new(LobbyHomeTarget.Settings, "SETTINGS とは？", ["アプリケーションを設定します！"], LobbyHomeAccent.Settings),
        new(LobbyHomeTarget.EngineProfiles, "ENGINE PROFILES とは？", ["思考エンジンの起動設定を管理します。"], LobbyHomeAccent.Engine),
        new(LobbyHomeTarget.EntryProfiles, "ENTRY PROFILES とは？", ["対局へ参加させる候補を準備します。"], LobbyHomeAccent.Entry),
    ];

    public static LobbyHomePresentation Create(int pageIndex = 0, IReadOnlyList<LobbyHomeItem>? catalog = null,
        IReadOnlyList<LobbyHomeHint>? hints = null)
    {
        var entries = (catalog ?? []).ToArray();
        var pageCount = Math.Max(1, (entries.Length + PageSize - 1) / PageSize);
        return new LobbyHomePresentation(
            "遊ぶプレイルームを選んでください。参加するエンジンやエントリーは上のメニューで準備できます。",
            [.. CommonItems, .. entries],
            [.. CommonHints, .. (hints ?? [])])
        {
            Catalog = entries,
            PageIndex = Math.Clamp(pageIndex, 0, pageCount - 1),
        };
    }
}

public sealed record LobbyHomePresentation(
    string Guidance,
    IReadOnlyList<LobbyHomeItem> Items,
    IReadOnlyList<LobbyHomeHint> Hints)
{
    public IReadOnlyList<LobbyHomeItem> Catalog { get; init; } = [];
    public int PageIndex { get; init; }
    public int PageCount => Math.Max(1, (Catalog.Count + LobbyHomePresenter.PageSize - 1) / LobbyHomePresenter.PageSize);
    public bool CanPrevious => PageIndex > 0;
    public bool CanNext => PageIndex + 1 < PageCount;
    public IReadOnlyList<LobbyHomeItem> VisibleItems => Catalog.Skip(PageIndex * LobbyHomePresenter.PageSize).Take(LobbyHomePresenter.PageSize).ToArray();
    public string? Select(int visibleIndex) => visibleIndex >= 0 && visibleIndex < VisibleItems.Count ? VisibleItems[visibleIndex].Target : null;

    public LobbyHomeItem GetItem(string target) =>
        Items.First(item => item.Target == target);

    public LobbyHomeHint GetHint(string target) =>
        Hints.First(hint => hint.Target == target);
}

public sealed record LobbyHomeItem(
    string Target,
    string Title,
    string Caption,
    LobbyHomeAccent Accent, string? ModuleId = null)
{
    public string? Badge { get; init; }
    public string? IconId { get; init; }
    public bool BeforeLocalApplications { get; init; }
    public string? ActionId { get; init; }
    public string? PageId { get; init; }
}

public sealed record LobbyHomeHint(
    string Target,
    string Heading,
    IReadOnlyList<string> BodyLines,
    LobbyHomeAccent Accent)
{
    public bool AnchorToItem { get; init; }
}

public static class LobbyHomeTarget
{
    public const string EntrySettings = "EntrySettings";
    public const string FormalApps = "FormalApps";
    public const string CasualApps = "CasualApps";
    public const string GamePlatform = "GamePlatform";
    public const string EngineProfiles = "EngineProfiles";
    public const string EntryProfiles = "EntryProfiles";
    public const string Settings = "Settings";
    public const string Connector = "Connector";
    public const string Connections = "Connections";
    public const string AnotherLobby = "AnotherLobby";
    public const string LocalApplication = "LocalApplication";
    public const string RegisterLocalApplication = "RegisterLocalApplication";
}

public enum LobbyHomeAccent
{
    Formal,
    Casual,
    Platform,
    Engine,
    Entry,
    Settings,
}
