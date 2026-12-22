namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.StickyNote;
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
        if (showHoverHints)
            DrawControlHint(drawingContext, mousePoint, drawSettingsHint);
        DrawInstallerButton(drawingContext, ApplicationSettingsScreen.Default.UpdateButton.Bounds,
            "インストーラーを更新", mousePoint, openInstaller: false);
        DrawInstallerButton(drawingContext, ApplicationSettingsScreen.Default.OpenInstallerButton.Bounds,
            "インストーラーを起動", mousePoint, openInstaller: true);
        ApplicationSettingsScreen.Default.DrawSettingsButton(drawingContext, mousePoint);
    }

    private void DrawControlHint(KfwStationeryDrawingTools drawingContext, Point mousePoint,
        Action<Vector2> drawSettingsHint)
    {
        var openInstallerBounds = ApplicationSettingsScreen.Default.OpenInstallerButton.Bounds;
        var updateBounds = ApplicationSettingsScreen.Default.UpdateButton.Bounds;
        var settingsBounds = ApplicationSettingsScreen.Default.SettingsButton.Bounds;
        if (openInstallerBounds.Contains(mousePoint))
            drawingContext.DrawStickyNote(StickyNoteKind.TitleUpdateHint,
                new Vector2(openInstallerBounds.Left, openInstallerBounds.Center.Y),
                new Color(99, 223, 185), new Color(82, 111, 114),
                "インストーラーを起動するとは？",
                ["共通インストーラーを前面に開き、", "このGUIを閉じます。", "GUIとEngineの更新は", "インストーラーから行います！"]);
        else if (updateBounds.Contains(mousePoint))
            drawingContext.DrawStickyNote(StickyNoteKind.TitleUpdateHint,
                new Vector2(updateBounds.Left, updateBounds.Center.Y),
                new Color(125, 225, 255), new Color(82, 111, 114),
                "インストーラーを更新するとは？",
                ["インストーラーを最新版にします。", "更新後、デスクトップへ", "ショートカットを作れます。"]);
        else if (settingsBounds.Contains(mousePoint))
            drawSettingsHint(SettingsHintConnectorTarget);
    }

    private static void DrawInstallerButton(KfwStationeryDrawingTools drawingContext,
        Rectangle bounds, string label, Point mousePoint, bool openInstaller)
    {
        var hovered = bounds.Contains(mousePoint);
        var color = hovered ? new Color(99, 223, 185) : new Color(180, 195, 195);
        drawingContext.FillRectangle(bounds, hovered ? new Color(36, 50, 58) : new Color(24, 31, 37));
        drawingContext.DrawRectangle(bounds, 2, hovered ? new Color(178, 219, 226) : new Color(82, 111, 114));
        var icon = new Rectangle(bounds.X + 12, bounds.Y + 11, 40, 40);
        drawingContext.DrawRectangle(icon, 2, color);
        drawingContext.DrawLine(new Vector2(icon.Left, icon.Top + 9), new Vector2(icon.Right, icon.Top + 9), 1, color);
        if (openInstaller)
        {
            drawingContext.DrawLine(new Vector2(icon.X + 13, icon.Y + 17), new Vector2(icon.X + 27, icon.Y + 25), 2, color);
            drawingContext.DrawLine(new Vector2(icon.X + 27, icon.Y + 25), new Vector2(icon.X + 13, icon.Y + 33), 2, color);
            drawingContext.DrawLine(new Vector2(icon.X + 13, icon.Y + 33), new Vector2(icon.X + 13, icon.Y + 17), 2, color);
        }
        else
        {
            drawingContext.DrawLine(new Vector2(icon.Center.X, icon.Y + 15), new Vector2(icon.Center.X, icon.Y + 31), 2, color);
            drawingContext.DrawLine(new Vector2(icon.Center.X - 7, icon.Y + 24), new Vector2(icon.Center.X, icon.Y + 31), 2, color);
            drawingContext.DrawLine(new Vector2(icon.Center.X + 7, icon.Y + 24), new Vector2(icon.Center.X, icon.Y + 31), 2, color);
        }
        drawingContext.DrawDynamicText(label,
            new Rectangle(bounds.X + 56, bounds.Y + 11, bounds.Width - 62, 42), color, 0.38f);
    }

    private static string GetDisplayVersion()
    {
        var version = typeof(TitleScreenShellRenderer).Assembly.GetName().Version;
        return version is null ? "VERSION" : $"v{version.Major}.{version.Minor}.{version.Build}";
    }
}
