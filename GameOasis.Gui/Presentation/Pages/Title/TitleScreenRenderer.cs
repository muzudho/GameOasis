namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using KifuwarabeGo2026.LobbyGui.Application;
using Microsoft.Xna.Framework;
using System;
using KifuwarabeGo2026.LobbyGui.MonoGame;
using StationeryUI.MonoGame;

public sealed class TitleScreenRenderer
{
    private readonly TitleScreenShellRenderer _shellRenderer = new();
    private readonly TitleScreenLayoutAdapter _layout = new();
    private readonly LobbyPageRenderer _pageRenderer;

    public TitleScreenRenderer(Func<KfwStationeryDrawingTools, string?, Rectangle, Color, bool>? drawRoomIcon = null)
    {
        _pageRenderer = new LobbyPageRenderer(_layout, drawRoomIcon);
    }

    public void Draw(KfwStationeryDrawingTools drawingContext, Point mousePoint,
        LobbyScreenPresentation lobby, Action drawProviderSelection, Action? drawDecoration = null)
    {
        _layout.Home = lobby.Home;
        var panel = _shellRenderer.DrawFrame(drawingContext, lobby.CurrentPage == LobbyPage.Home, drawDecoration);
        _pageRenderer.Draw(lobby, drawingContext, panel, mousePoint,
            _shellRenderer.SettingsHintConnectorTarget, drawProviderSelection);
        if (lobby.CurrentPage != LobbyPage.Home) _shellRenderer.DrawControls(drawingContext, mousePoint,
            lobby.CurrentPage == LobbyPage.Home,
            connectorTarget => _pageRenderer.DrawHomeHint(
                lobby.Home.GetHint(LobbyHomeTarget.Settings), connectorTarget));
    }

}
