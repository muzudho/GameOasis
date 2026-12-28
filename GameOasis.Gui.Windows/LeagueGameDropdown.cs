namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Linq;
using global::StationeryUI.MonoGame;
using global::StationeryUI.MonoGame.Controls.Button;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using Microsoft.Xna.Framework;

/// <summary>One slot per visible row, regardless of how many league services are registered.</summary>
internal sealed class LeagueGameDropdown
{
    internal const int PageSize = 8;
    internal Button Toggle { get; } = new(new(176, 305, 768, 52), "", .42f);
    private readonly Button[] rows = Enumerable.Range(0, PageSize)
        .Select(i => new Button(new Rectangle(176, 357 + i * 54, 768, 54), "", .42f)).ToArray();
    private readonly Button previous = new(new(176, 789, 186, 54), "PREV", .38f);
    private readonly Button next = new(new(758, 789, 186, 54), "NEXT", .38f);
    internal LeagueServiceRegistration[] Items { get; private set; } = [];
    internal bool IsOpen { get; private set; }
    internal int Page { get; private set; }
    private int PageCount => (Items.Length + PageSize - 1) / PageSize;
    private int VisibleCount => Math.Min(PageSize, Items.Length - Page * PageSize);

    internal string? Refresh()
    {
        var services = PlayRoomHostRegistry.ReadLeagueServices(out var problem);
        Items = services.OrderBy(service => service.Game.HourlyStartMinute ?? 60)
            .ThenBy(service => service.Game.DisplayName, StringComparer.CurrentCulture).ToArray();
        Close();
        Page = 0;
        return problem;
    }

    internal string? Open(string selectedKey)
    {
        var problem = Refresh();
        Page = Math.Max(0, Array.FindIndex(Items, app => app.GameKey == selectedKey)) / PageSize;
        IsOpen = Items.Length > 0;
        return problem;
    }

    internal void Close() => IsOpen = false;

    internal void ChangePage(int delta)
    {
        if (IsOpen) Page = Math.Clamp(Page + delta, 0, PageCount - 1);
    }

    internal LeagueServiceRegistration? Click(Point point)
    {
        if (!IsOpen) return null;
        if (PageCount > 1 && previous.Bounds.Contains(point)) { ChangePage(-1); return null; }
        if (PageCount > 1 && next.Bounds.Contains(point)) { ChangePage(1); return null; }
        Close();
        for (var slot = 0; slot < VisibleCount; slot++)
            if (rows[slot].Bounds.Contains(point)) return Items[Page * PageSize + slot];
        return null;
    }

    internal void Draw(KfwStationeryDrawingTools draw, Point mouse, LeagueServiceRegistration selected)
    {
        Toggle.Draw(mouse, draw);
        var color = Toggle.IsEnabled ? Color.White : new Color(155, 167, 175);
        draw.DrawFittedText("競技", new(194, 305, 96, 52), color, .38f);
        draw.DrawDynamicText(selected.Game.DisplayName, new(302, 310, 574, 42), color, .46f);
        draw.DrawFittedText("▼", new(886, 305, 48, 52), color, .38f);
        if (!IsOpen) return;

        var height = VisibleCount * 54 + (PageCount > 1 ? 54 : 0);
        var panel = new Rectangle(174, 355, 772, height + 4);
        draw.FillRectangle(panel, new Color(19, 24, 31));
        draw.DrawRectangle(panel, 2, new Color(116, 145, 146));
        for (var slot = 0; slot < VisibleCount; slot++)
        {
            var app = Items[Page * PageSize + slot];
            var row = rows[slot];
            row.IsSelected = app.GameKey == selected.GameKey;
            row.Draw(mouse, draw);
            var bounds = row.Bounds;
            draw.DrawDynamicText(app.Game.DisplayName, new(bounds.X + 16, bounds.Y + 5, bounds.Width - 32, bounds.Height - 10),
                row.IsSelected ? new Color(147, 244, 200) : Color.White, .44f);
        }
        if (PageCount <= 1) return;
        previous.IsEnabled = Page > 0;
        next.IsEnabled = Page + 1 < PageCount;
        previous.Draw(mouse, draw);
        next.Draw(mouse, draw);
        draw.DrawFittedText($"{Page + 1} / {PageCount}", new(364, 789, 392, 54), Color.White, .38f);
    }
}
