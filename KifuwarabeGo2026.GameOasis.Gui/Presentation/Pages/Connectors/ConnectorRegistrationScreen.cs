namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connectors;

using System;
using System.Collections.Generic;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;

public sealed class ConnectorRegistrationScreen
{
    public static ConnectorRegistrationScreen Default { get; } = new();
    public Button Back { get; } = new(new Rectangle(1500, 140, 200, 60), "BACK", .4f);
    public Button Add { get; } = new(new Rectangle(1230, 710, 450, 64), "ADD BUNDLED", .35f);
    public Button Browse { get; } = new(new Rectangle(180, 710, 450, 64), "REGISTER EXE...", .4f);
    public Button Remove { get; } = new(new Rectangle(1430, 350, 250, 64), "REMOVE", .4f);
    public Button Update { get; } = new(new Rectangle(1430, 450, 250, 64), "バージョン更新", .35f);
    public Button Previous { get; } = new(new Rectangle(180, 590, 180, 54), "PREV", .35f);
    public Button Next { get; } = new(new Rectangle(380, 590, 180, 54), "NEXT", .35f);
    public static Rectangle Row(int index) => new(180, 330 + index * 80, 1200, 74);
    public void Draw(KfwStationeryDrawingTools drawing, Point mousePosition,
        IReadOnlyList<ConnectorRegistration> registrations, int selectedIndex, bool running, string message,
        bool updating = false, ConnectorRegistration? bundled = null)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition);
        drawing.Begin(); drawing.DrawBackground();
        drawing.FillRectangle(new Rectangle(100, 76, 1720, 932), new Color(21, 25, 32));
        drawing.DrawDynamicText("コネクター登録", new Rectangle(180, 140, 1100, 65), Color.White, .7f);
        Back.Draw(mouse, drawing);
        drawing.DrawDynamicText("登録済みコネクター", new Rectangle(180, 270, 1100, 50), new Color(99, 223, 185), .48f);
        var page = Math.Max(0, selectedIndex) / 3;
        for (var i = 0; i < 3 && page * 3 + i < registrations.Count; i++)
        {
            var index = page * 3 + i; var entry = registrations[index]; var row = Row(i);
            drawing.FillRectangle(row, index == selectedIndex ? new Color(46, 70, 78) : new Color(31, 43, 50));
            drawing.DrawDynamicText(entry.DisplayName + "  v" + entry.Version,
                new Rectangle(row.X + 18, row.Y + 7, row.Width - 36, 32), Color.White, .4f);
            drawing.DrawDynamicText(string.IsNullOrEmpty(entry.ExecutablePath) ? "同梱 / " + entry.Protocol : entry.ExecutablePath,
                new Rectangle(row.X + 18, row.Y + 42, row.Width - 36, 25), new Color(180, 195, 195), .27f);
        }
        if (registrations.Count == 0) drawing.DrawDynamicText("登録済みコネクターはありません。", new Rectangle(210, 355, 1100, 50), Color.White, .45f);
        if (registrations.Count > 0 && !running && !updating)
        {
            Remove.Draw(mouse, drawing);
            if (KifuwarabeGo2026.GameOasis.Storage.ConnectorPackageUpdater.Supports(registrations[Math.Clamp(selectedIndex, 0, registrations.Count - 1)])) Update.Draw(mouse, drawing);
        }
        if (running || updating) drawing.DrawDynamicText(updating ? "コネクター更新中" : "選択中のコネクターは接続中", new Rectangle(1390, 420, 340, 100), new Color(255, 190, 92), .35f);
        if (page > 0) Previous.Draw(mouse, drawing);
        if ((page + 1) * 3 < registrations.Count) Next.Draw(mouse, drawing);
        if (!updating) Browse.Draw(mouse, drawing);
        if (!updating && bundled is not null)
        {
            Add.Label = "ADD BUNDLED " + bundled.Protocol;
            Add.Draw(mouse, drawing);
        }
        drawing.DrawDynamicText("REGISTER EXE：解凍したフォルダーの.exeを選択します。同じ場所のconnector.jsonを読み込みます。",
            new Rectangle(180, 800, 1520, 60), new Color(180, 195, 195), .36f);
        drawing.DrawDynamicText("バージョン更新：GitHub の安定版を取得して登録先を切替。接続設定と元の配布フォルダーは残します。",
            new Rectangle(180, 870, 1520, 50), new Color(180, 195, 195), .34f);
        drawing.DrawDynamicText(message, new Rectangle(180, 935, 1520, 50), new Color(255, 210, 140), .34f);
        drawing.End();
    }
}
