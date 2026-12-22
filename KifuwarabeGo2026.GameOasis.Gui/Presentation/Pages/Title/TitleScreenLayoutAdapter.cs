namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using System;
using KifuwarabeGo2026.LobbyGui.Application;
using KifuwarabeGo2026.LobbyGui.MonoGame;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;

/// <summary>描画と入力が同じTitleScreenの座標・コントロールを使用するためのアダプター。</summary>
public sealed class TitleScreenLayoutAdapter(LobbyHomePresentation? home = null) : ILobbyPageLayout
{
    private readonly TitleScreen _screen = TitleScreen.Default;
    public LobbyHomePresentation Home { get; set; } = home ?? LobbyHomePresenter.Create();

    public Rectangle GetItemBounds(string target)
    {
        if (target == LobbyHomeTarget.EngineProfiles) return _screen.EngineProfilesButton.Bounds;
        if (target == LobbyHomeTarget.EntryProfiles) return _screen.EntryProfilesButton.Bounds;
        var items = Home.Catalog;
        for (var index = 0; index < items.Count; index++)
            if (items[index].Target == target) return LobbyPortalLayout.Card(index % LobbyHomePresenter.PageSize);

        if (target == LobbyHomeTarget.GamePlatform) return _screen.GamePlatformLabelBounds;
        throw new ArgumentOutOfRangeException(nameof(target), target, "Not a home item.");
    }

    public Rectangle GetSectionBounds(string target) => target switch
    {
        LobbyHomeTarget.EntrySettings => _screen.EntrySettingsLabelBounds,
        LobbyHomeTarget.FormalApps => _screen.FormalAppsLabelBounds,
        LobbyHomeTarget.CasualApps => _screen.CasualAppsLabelBounds,
        LobbyHomeTarget.GamePlatform => _screen.GamePlatformLabelBounds,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Not a home section."),
    };

    public Rectangle GetGameOasisItemBounds(int index) => TitleScreen.GetGameOasisPlaySpaceBounds(index);

    public void DrawHomeLabels(KfwStationeryDrawingTools drawingContext)
    {
        _screen.EntrySettingsLabel.Draw(drawingContext);
        _screen.FormalAppsLabel.Draw(drawingContext);
        _screen.CasualAppsLabel.Draw(drawingContext);
        _screen.GamePlatformLabel.Draw(drawingContext);
    }

    public void DrawBackButton(Point mousePoint, KfwStationeryDrawingTools drawingContext, bool focused)
    {
        _screen.BackButton.IsSelected = focused;
        _screen.BackButton.Draw(mousePoint, drawingContext);
    }
}
