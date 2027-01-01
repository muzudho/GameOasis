namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

using StationeryUI.MonoGame;
using Microsoft.Xna.Framework;
using System;
using KifuwarabeGo2026.LobbyGui.MonoGame;

public enum LobbyCommand { Restart, UpdateInstaller, OpenInstaller }

/// <summary>Drawing and hit testing share the same bounds on the top and bottom bars.</summary>
public sealed class LobbyCommandMenu
{
    private static readonly LobbyCommand[] Commands = Enum.GetValues<LobbyCommand>();
    public LobbyCommand Selected { get; private set; } = LobbyCommand.Restart;
    public bool IsOpen { get; private set; }

    public static Rectangle Selector(bool home) => home ? LobbyPortalLayout.ActionSelector : new(1316, 972, 340, 62);
    public static Rectangle Execute(bool home) => home ? LobbyPortalLayout.ExecuteAction : new(1668, 972, 100, 62);
    public static Rectangle Row(bool home, int slot)
    {
        var field = Selector(home);
        const int height = 60;
        var top = home ? field.Bottom : field.Top - Commands.Length * height;
        return new(field.X, top + slot * height, field.Width, height);
    }

    public void Close() => IsOpen = false;

    public bool TryClick(Point point, bool home, out LobbyCommand? execute)
    {
        execute = null;
        if (IsOpen)
        {
            Close();
            for (var index = 0; index < Commands.Length; index++)
                if (Row(home, index).Contains(point)) Selected = Commands[index];
            return true; // The menu covers lobby cards. An outside click only dismisses it.
        }
        if (Selector(home).Contains(point)) IsOpen = true;
        else if (Execute(home).Contains(point)) execute = Selected;
        else return false;
        return true;
    }

    private static string Label(LobbyCommand command) => command switch
    {
        LobbyCommand.Restart => "ゲームオアシス再起動",
        LobbyCommand.UpdateInstaller => "インストーラーを更新",
        LobbyCommand.OpenInstaller => "インストーラーを起動",
        _ => throw new ArgumentOutOfRangeException(nameof(command)),
    };

    internal void Draw(KfwStationeryDrawingTools draw, Point point, bool home)
    {
        var field = Selector(home);
        var accent = new Color(99, 223, 185);
        var border = new Color(77, 103, 114);
        var surface = new Color(28, 37, 45);
        var hover = new Color(40, 59, 66);
        var overField = field.Contains(point) || IsOpen;
        draw.FillRectangle(field, overField ? hover : surface);
        draw.DrawRectangle(field, 2, overField ? accent : border);
        draw.DrawDynamicText(Label(Selected), new(field.X + 16, field.Y + 10, field.Width - 64, field.Height - 20), Color.White, .42f);
        var arrow = new Vector2(field.Right - 28, field.Center.Y);
        var delta = IsOpen ? -6 : 6;
        draw.DrawLine(arrow + new Vector2(-10, -delta), arrow + new Vector2(0, delta), 3, accent);
        draw.DrawLine(arrow + new Vector2(10, -delta), arrow + new Vector2(0, delta), 3, accent);

        var run = Execute(home);
        var hot = !IsOpen && run.Contains(point);
        draw.FillRectangle(run, hot ? accent : new Color(32, 62, 61));
        draw.DrawRectangle(run, 2, accent);
        draw.DrawDynamicText("実行", new(run.Center.X - 37, run.Y + 10, 74, run.Height - 20),
            hot ? surface : accent, .44f);
        if (!IsOpen) return;
        for (var index = 0; index < Commands.Length; index++)
        {
            var row = Row(home, index);
            var selected = Selected == Commands[index];
            draw.FillRectangle(row, row.Contains(point) ? hover : surface);
            draw.DrawRectangle(row, 1, selected ? accent : border);
            if (selected) draw.FillRectangle(new(row.X, row.Y, 5, row.Height), accent);
            draw.DrawDynamicText(Label(Commands[index]), new(row.X + 16, row.Y + 9, row.Width - 32, row.Height - 18),
                selected ? accent : Color.White, .41f);
        }
    }
}
