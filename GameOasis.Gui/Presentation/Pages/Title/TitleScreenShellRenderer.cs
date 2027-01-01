namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;
using StationeryUI.MonoGame;
using Microsoft.Xna.Framework;
using System;
using KifuwarabeGo2026.LobbyGui.MonoGame;

/// <summary>Lobbyページ内容の外側にある互換タイトル画面の装飾と共通操作を描画します。</summary>
public sealed class TitleScreenShellRenderer
{
    public Rectangle DrawFrame(KfwStationeryDrawingTools drawingContext, bool portal = false, Action? drawDecoration = null)
    {
        if (portal)
            return LobbyPortalFrame.Draw(drawingContext, GetDisplayVersion());
        drawDecoration?.Invoke();

        var titleScreen = TitleScreen.Default;
        var panel = titleScreen.PanelBounds;
        drawingContext.FillRectangle(
            new Rectangle(panel.X + 18, panel.Y + 20, panel.Width, panel.Height),
            new Color(0, 0, 0, 130));
        drawingContext.FillRectangle(panel, new Color(21, 25, 32, 242));
        drawingContext.DrawRectangle(panel, 2, new Color(82, 111, 114));

        drawingContext.DrawGameOasisLogo(new Rectangle(panel.X + 54, panel.Y + 50, 600, 98));
        drawingContext.DrawText(GetDisplayVersion(),
            new Vector2(panel.X + 790, panel.Y + 91), new Color(99, 223, 185), 0.38f);
        drawingContext.DrawLine(new Vector2(panel.X + 790, panel.Y + 126),
            new Vector2(panel.X + 958, panel.Y + 126), 2, new Color(99, 223, 185, 120));
        return panel;
    }

    public Vector2 SettingsHintConnectorTarget
    {
        get
        {
            var bounds = ApplicationSettingsScreen.Default.SettingsButton.Bounds;
            return new Vector2(bounds.Left - 14, bounds.Center.Y);
        }
    }

    public void DrawControls(KfwStationeryDrawingTools drawingContext, Point mousePoint,
        bool showHoverHints, Action<Vector2> drawSettingsHint)
    {
        if (showHoverHints && ApplicationSettingsScreen.Default.SettingsButton.Bounds.Contains(mousePoint))
            drawSettingsHint(SettingsHintConnectorTarget);
        ApplicationSettingsScreen.Default.DrawSettingsButton(drawingContext, mousePoint);
    }

    private static string GetDisplayVersion()
    {
        var version = typeof(TitleScreenShellRenderer).Assembly.GetName().Version;
        return version is null ? "VERSION" : $"v{version.Major}.{version.Minor}.{version.Build}";
    }
}
