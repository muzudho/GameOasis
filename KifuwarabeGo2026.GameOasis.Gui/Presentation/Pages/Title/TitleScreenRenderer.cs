namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using KifuwarabeGo2026.LobbyGui.Application;
using Microsoft.Xna.Framework;
using System;
using KifuwarabeGo2026.LobbyGui.MonoGame;
using StationeryUI.MonoGame;

public sealed class TitleScreenRenderer
{
    private readonly TitleScreenShellRenderer _shellRenderer = new();
    private readonly LobbyPageRenderer _pageRenderer = new(new TitleScreenLayoutAdapter());

    public void Draw(KfwStationeryDrawingTools drawingContext, Point mousePoint,
        LobbyScreenPresentation lobby, Action drawProviderSelection, Action? drawDecoration = null)
    {
        var panel = _shellRenderer.DrawFrame(drawingContext, lobby.CurrentPage == LobbyPage.Home, drawDecoration);
        _pageRenderer.Draw(lobby, drawingContext, panel, mousePoint,
            _shellRenderer.SettingsHintConnectorTarget, drawProviderSelection);
        if (lobby.CurrentPage != LobbyPage.Home) _shellRenderer.DrawControls(drawingContext, mousePoint,
            lobby.CurrentPage == LobbyPage.Home,
            connectorTarget => _pageRenderer.DrawHomeHint(
                lobby.Home.GetHint(LobbyHomeTarget.Settings), connectorTarget));
    }

}
