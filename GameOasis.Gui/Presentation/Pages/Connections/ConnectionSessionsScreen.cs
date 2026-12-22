namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Connections;

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;
using KifuwarabeGo2026.GameOasis.Application.Connections;

public static class ConnectionSessionsScreen
{
    public static Button Back { get; } = new(new(1480, 128, 210, 58), "LOBBY", .38f);
    public static Button Open { get; } = new(new(180, 872, 340, 60), "CONNECTION SCREEN", .3f);
    public static Button Watch { get; } = new(new(550, 872, 290, 60), "WATCH GAME", .35f);
    public static Button Stop { get; } = new(new(870, 872, 290, 60), "DISCONNECT", .35f);
    public static Button Confirm { get; } = new(new(1180, 872, 250, 60), "DISCONNECT?", .3f);
    public static Button Cancel { get; } = new(new(1450, 872, 230, 60), "CANCEL", .35f);
    public static Rectangle Row(int slot) => new(180, 290 + slot * 100, 1500, 88);
    public static string Phase(RemoteConnectionPhase phase) => phase switch
    { RemoteConnectionPhase.Playing => "対局中", RemoteConnectionPhase.Waiting => "接続中／対局待ち", RemoteConnectionPhase.Stopping => "切断中", RemoteConnectionPhase.Finished => "対局終了", RemoteConnectionPhase.Disconnected => "切断済み", RemoteConnectionPhase.Error => "エラー", RemoteConnectionPhase.Reconnecting => "再接続待ち", _ => "準備中" };
    public static void Draw(KfwStationeryDrawingTools draw, Point mousePosition, IReadOnlyList<RemoteConnectionSnapshot> rows, string selectedId, bool confirming, string message, string instance)
    {
        var mouse = draw.ToVirtualPoint(mousePosition); draw.Begin(); draw.DrawBackground();
        draw.FillRectangle(new(100, 76, 1720, 932), new Color(21, 25, 32));
        void Text(string value, Rectangle bounds, float scale = .38f, Color? color = null) => draw.DrawDynamicText(value.Length > 100 ? value[..97] + "..." : value, bounds, color ?? Color.White, scale);
        Text("接続状況", new(180, 128, 700, 70), .7f); Back.Draw(mouse, draw);
        Text($"このロビーの接続: {rows.Count(row => row.Activity.IsRunning)} 件稼働中   {instance}", new(180, 218, 1500, 44), .36f, new Color(145, 215, 205));
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i]; var box = Row(i);
            draw.FillRectangle(box, row.Id == selectedId ? new Color(32, 73, 73) : new Color(14, 19, 25));
            Text(row.Info.Game + " / " + row.Info.Connector, new(box.X + 14, box.Y + 12, 270, 32), .4f);
            Text(row.Info.Destination, new(box.X + 305, box.Y + 12, 650, 32), .34f);
            Text(Phase(row.Activity.Phase), new(box.X + 1020, box.Y + 12, 450, 32), .37f, row.Activity.Phase == RemoteConnectionPhase.Error ? new Color(255, 140, 120) : new Color(165, 225, 205));
            Text(row.Info.Entry, new(box.X + 14, box.Y + 51, 650, 28), .32f);
            Text(row.Activity.MoveNumber > 0 ? $"{row.Activity.MoveNumber} 手  {row.Activity.Status}" : row.Activity.Status,
                new(box.X + 710, box.Y + 51, 760, 28), .28f, new Color(190, 200, 210));
        }
        if (rows.Count == 0) Text("接続はまだありません。コネクターから接続を開始してください。", new(180, 310, 1500, 70), .4f);
        var selected = rows.FirstOrDefault(row => row.Id == selectedId);
        Open.IsEnabled = selected is not null; Watch.IsEnabled = selected?.Activity.CanWatch == true;
        Stop.IsEnabled = selected?.Activity.IsRunning == true && selected.Activity.Phase != RemoteConnectionPhase.Stopping;
        if (confirming) { Confirm.Draw(mouse, draw); Cancel.Draw(mouse, draw); }
        else { Open.Draw(mouse, draw); Watch.Draw(mouse, draw); Stop.Draw(mouse, draw); }
        Text(message, new(180, 804, 1500, 44), .33f, new Color(255, 205, 145));
        Text("ロビーや別の画面へ移動しても接続は続きます。このロビーを終了すると接続を終了します。", new(180, 956, 1500, 35), .31f);
        draw.End();
    }
}
