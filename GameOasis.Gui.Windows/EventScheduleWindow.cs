namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Text.Json;
using global::GameOasis.Shared.LocalApplications;
using global::StationeryUI.MonoGame;
using global::StationeryUI.MonoGame.Controls.Button;
using global::StationeryUI.Windows;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

internal sealed class EventScheduleWindow : Game
{
    private enum Transport { Resume, Pause, Exclude }

    private const int PageSize = 4;
    private const int RowHeight = 132;
    private static readonly Color Muted = new(180, 195, 195);
    private static readonly Color Accent = new(147, 244, 200);
    private static readonly Rectangle ResumePanel = new(520, 260, 880, 555);
    private static readonly int[] MinuteSteps = [-15, -1, 1, 15];
    private static readonly string[] StepLabels = ["−15", "−1", "+1", "+15"];

    private readonly GraphicsDeviceManager graphics;
    private readonly Button close = new(new(1500, 128, 205, 58), "CLOSE", .4f);
    private readonly Button readErrorEditor = new(new(1430, 949, 270, 42), "エディターで開く", .36f);
    private readonly IDesktopLauncher desktop = new WindowsDesktopLauncher();
    private readonly Button previous = new(new(1220, 886, 205, 56), "PREV", .38f);
    private readonly Button next = new(new(1490, 886, 205, 56), "NEXT", .38f);
    private readonly Button keepTiming = new(new(565, 398, 380, 55), "元の予約間隔を使う", .43f);
    private readonly Button specifyTiming = new(new(965, 398, 380, 55), "間隔を指定する", .43f);
    private readonly Button cancelResume = new(new(945, 720, 190, 56), "キャンセル", .42f);
    private readonly Button confirmResume = new(new(1155, 720, 190, 56), "再開", .47f);
    private readonly Button stopRepetition = new(new(565, 720, 340, 56), "繰り返しを解除", .42f);
    private readonly Button saveRepetition = new(new(1155, 720, 190, 56), "設定する", .47f);
    private ScreenCanvas? canvas;
    private KfwStationeryDrawingTools? drawing;
    private LeagueEventRow[] rows = [];
    private (DateTimeOffset? NextAt, string? RelativeStart)[] timings = [];
    private DateTimeOffset timingSnapshot;
    private MouseState oldMouse;
    private KeyboardState oldKeyboard;
    private DateTime refreshAt;
    private string? readError;
    private Guid? resumeTarget;
    private Guid? repetitionTarget;
    private int repetitionDelay;
    private bool customTiming;
    private int firstDelay;
    private int intervalMinutes;
    private int page;
    private int PageCount => Math.Max(1, (rows.Length + PageSize - 1) / PageSize);

    internal EventScheduleWindow()
    {
        try { LeagueScheduleWorker.EnsureStarted(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            readError = error.Message;
        }
        graphics = new(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            SynchronizeWithVerticalRetrace = true,
        };
        Window.Title = $"Game Oasis | Event Schedule [PID {Environment.ProcessId}]";
        Window.AllowUserResizing = true;
        IsMouseVisible = true;
        Content.RootDirectory = "Content";
    }

    protected override void LoadContent()
    {
        new WindowsWindowIconService().TryApply(Window.Handle);
        var surface = new ScreenCanvas(GraphicsDevice, Content);
        canvas = surface;
        drawing = new KfwStationeryDrawingTools(surface, new WindowsTextRasterizer(),
            (center, radius, black) => surface.DrawCircle(center, radius, black ? new Color(20, 24, 28) : new Color(235, 235, 228)));
    }

    protected override void UnloadContent()
    {
        drawing?.Dispose();
        canvas?.Dispose();
        base.UnloadContent();
    }

    protected override void Update(GameTime gameTime)
    {
        var now = DateTime.UtcNow;
        if (now >= refreshAt)
        {
            refreshAt = now.AddSeconds(1);
            try
            {
                rows = LeagueEventStore.Listed();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                rows = [];
                readError = error.Message;
            }
            timingSnapshot = DateTimeOffset.Now;
            var upcoming = rows.Select(row => (Row: row, Start: NextStart(row, timingSnapshot))).ToArray();
            timings = upcoming.Select(item =>
                (item.Start, ScheduleDifference(item.Row, item.Start, upcoming, timingSnapshot))).ToArray();
            page = Math.Min(page, PageCount - 1);
        }
        var mouse = Mouse.GetState();
        var keyboard = Keyboard.GetState();
        if (IsActive && drawing is not null)
        {
            if (keyboard.IsKeyDown(Keys.Escape) && oldKeyboard.IsKeyUp(Keys.Escape))
            {
                if (repetitionTarget.HasValue) repetitionTarget = null;
                else if (resumeTarget.HasValue) resumeTarget = null;
                else Exit();
            }
            else if (mouse.LeftButton == ButtonState.Pressed && oldMouse.LeftButton == ButtonState.Released)
            {
                var point = drawing.ToVirtualPoint(mouse.Position);
                if (repetitionTarget.HasValue) ClickRepetitionPanel(point);
                else if (resumeTarget.HasValue) ClickResumePanel(point);
                else if (readError is { } error && readErrorEditor.IsHit(point)) OpenError("イベントスケジュール", error);
                else if (close.IsHit(point)) Exit();
                else if (page > 0 && previous.IsHit(point)) page--;
                else if (page + 1 < PageCount && next.IsHit(point)) page++;
                else ClickTransport(point);
            }
        }
        oldMouse = mouse;
        oldKeyboard = keyboard;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(12, 18, 23));
        if (drawing is not { } draw) return;
        var mouse = draw.ToVirtualPoint(Mouse.GetState().Position);
        draw.Begin();
        draw.DrawBackground();
        var panel = new Rectangle(138, 98, 1644, 914);
        draw.FillRectangle(panel, new Color(19, 24, 31, 245));
        draw.DrawRectangle(panel, 2, new Color(76, 107, 110));
        draw.DrawFittedText("イベントスケジュール", new(176, 122, 1050, 68), Color.White, .76f);
        close.Draw(mouse, draw);
        draw.DrawFittedText($"ローカルリーグ · 稼働中 {rows.Count(row => row.IsActive)} 件", new(180, 213, 1200, 50), Accent, .48f);

        if (rows.Length == 0)
        {
            draw.DrawDynamicText("予約中のローカルリーグはありません。",
                new(180, 302, 1400, 60), Muted, .46f);
        }
        string? timingDetails = null;
        Rectangle timingTip = default;
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            if (index >= rows.Length) break;
            var y = RowY(slot);
            var row = rows[index];
            var timing = timings[index];
            DrawRow(draw, mouse, row, y, timing.NextAt, timing.RelativeStart, timingSnapshot);
            if (TimingBounds(y).Contains(mouse))
            {
                timingDetails = TimingDetails(row, timing.NextAt);
                timingTip = new Rectangle(460, y + 48, 510, 42);
            }
        }
        if (PageCount > 1)
        {
            previous.IsEnabled = page > 0;
            next.IsEnabled = page + 1 < PageCount;
            previous.Draw(mouse, draw);
            next.Draw(mouse, draw);
            draw.DrawFittedText($"{page + 1} / {PageCount}", new(180, 886, 400, 56), Muted, .4f);
        }
        if (readError is not null)
        {
            draw.DrawDynamicText(readError, new(180, 951, 1235, 40), Color.Orange, .39f);
            readErrorEditor.Draw(mouse, draw);
        }
        if (repetitionTarget.HasValue) DrawRepetitionPanel(draw, mouse);
        else if (resumeTarget.HasValue) DrawResumePanel(draw, mouse);
        else if (TransportAt(mouse) is { } hovered)
        {
            var label = hovered.Action switch
            {
                Transport.Resume => "再開",
                Transport.Pause => "一時停止",
                _ => "リストから除外",
            };
            DrawTooltip(draw, label, new(hovered.Bounds.Center.X - 109, hovered.Bounds.Bottom + 8, 218, 42));
        }
        else if (!string.IsNullOrEmpty(timingDetails)) DrawTooltip(draw, timingDetails, timingTip);
        draw.End();
        base.Draw(gameTime);
    }

    private static int RowY(int slot) => 288 + slot * (RowHeight + 16);

    private static Rectangle TimingBounds(int y) => new(460, y + 9, 560, 36);
    private static Button RowErrorEditor(int y) => new(new(720, y + 86, 250, 38), "エディターで開く", .32f);

    private static string? RowError(LeagueEventRow row)
    {
        string[] messages = new[] { row.Status?.Error, row.Status?.LastFileIssue }
            .OfType<string>().Where(message => !string.IsNullOrWhiteSpace(message)).ToArray();
        return messages.Length == 0 ? null : string.Join(Environment.NewLine + Environment.NewLine, messages);
    }

    private void OpenError(string caption, string message)
    {
        if (ErrorDetailsText.Open(desktop, caption, message) is { } failure)
            readError = message + Environment.NewLine + failure;
    }

    private static void DrawTooltip(KfwStationeryDrawingTools draw, string label, Rectangle bounds)
    {
        draw.FillRectangle(bounds, new Color(13, 23, 29));
        draw.DrawRectangle(bounds, 2, new Color(103, 146, 148));
        draw.DrawFittedText(label, new(bounds.X + 11, bounds.Y, bounds.Width - 22, bounds.Height), Color.White, .41f);
    }

    private static Rectangle TransportBounds(int y, Transport action) =>
        new(1446 + 82 * (int)action, y + (RowHeight - 50) / 2, 70, 50);

    private (LeagueEventRow Row, Rectangle Bounds, Transport Action)? TransportAt(Point point)
    {
        for (var slot = 0; slot < PageSize; slot++)
        {
            var index = page * PageSize + slot;
            if (index >= rows.Length) break;
            for (var action = Transport.Resume; action <= Transport.Exclude; action++)
            {
                var bounds = TransportBounds(RowY(slot), action);
                if (bounds.Contains(point)) return (rows[index], bounds, action);
            }
        }
        return null;
    }

    private void ClickTransport(Point point)
    {
        for (var slot = 0; slot < PageSize && page * PageSize + slot < rows.Length; slot++)
        {
            var candidate = rows[page * PageSize + slot];
            if (RowError(candidate) is { } error && RowErrorEditor(RowY(slot)).IsHit(point))
            {
                OpenError(candidate.Reservation.Game, error);
                return;
            }
            if (!candidate.Reservation.RotatingHour || !RepetitionBounds(RowY(slot)).Contains(point)) continue;
            repetitionTarget = candidate.Reservation.Id;
            repetitionDelay = candidate.Repetition?.DelayMinutes ?? 0;
            return;
        }
        if (TransportAt(point) is not { } transport) return;
        var row = transport.Row;
        switch (transport.Action)
        {
            case Transport.Resume when row.CanResume:
                resumeTarget = row.Reservation.Id;
                customTiming = row.Resume?.IntervalMinutes is not null;
                firstDelay = row.Resume?.FirstDelayMinutes ?? 0;
                intervalMinutes = row.Resume?.IntervalMinutes ?? Math.Max(1, (int)row.Reservation.Interval.TotalMinutes);
                break;
            case Transport.Pause when row.IsActive:
                ApplyScheduleChange(() => LeagueEventStore.Pause(row.Reservation.Id));
                break;
            case Transport.Exclude:
                ApplyScheduleChange(() => LeagueEventStore.Exclude(row.Reservation.Id));
                break;
        }
    }

    private void ApplyScheduleChange(Action change)
    {
        try
        {
            change();
            readError = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            readError = error.Message;
        }
        refreshAt = DateTime.MinValue;
    }

    private void ClickResumePanel(Point point)
    {
        if (cancelResume.IsHit(point))
        {
            resumeTarget = null;
            return;
        }
        if (keepTiming.IsHit(point)) customTiming = false;
        else if (specifyTiming.IsHit(point)) customTiming = true;
        else if (confirmResume.IsHit(point) && rows.Any(row => row.Reservation.Id == resumeTarget && row.CanResume))
        {
            var id = resumeTarget!.Value;
            ApplyScheduleChange(() =>
            {
                LeagueEventStore.Resume(id, customTiming ? firstDelay : null, customTiming ? intervalMinutes : null);
                LeagueScheduleWorker.EnsureStarted();
            });
            resumeTarget = null;
        }
        else if (customTiming)
        {
            for (var step = 0; step < MinuteSteps.Length; step++)
            {
                if (StepBounds(500, step).Contains(point)) firstDelay = Math.Clamp(firstDelay + MinuteSteps[step], 0, 1440);
                if (StepBounds(580, step).Contains(point)) intervalMinutes = Math.Clamp(intervalMinutes + MinuteSteps[step], 1, 1440);
            }
        }
    }

    private static Rectangle RepetitionBounds(int y) => new(1446, y + 97, 234, 31);

    private void ClickRepetitionPanel(Point point)
    {
        var target = rows.FirstOrDefault(row => row.Reservation.Id == repetitionTarget);
        if (cancelResume.IsHit(point))
        {
            repetitionTarget = null;
            return;
        }
        if (target is null) return;
        var enable = saveRepetition.IsHit(point);
        if (enable || target.Repetition is not null && stopRepetition.IsHit(point))
        {
            ApplyScheduleChange(() =>
            {
                LeagueEventStore.SetRepetition(target.Reservation.Id, enable ? repetitionDelay : null);
                if (enable) LeagueScheduleWorker.EnsureStarted();
            });
            repetitionTarget = null;
            return;
        }
        for (var step = 0; step < MinuteSteps.Length; step++)
            if (StepBounds(500, step).Contains(point))
                repetitionDelay = Math.Clamp(repetitionDelay + MinuteSteps[step], 0, 1440);
    }

    private void DrawRepetitionPanel(KfwStationeryDrawingTools draw, Point mouse)
    {
        var target = rows.FirstOrDefault(row => row.Reservation.Id == repetitionTarget);
        draw.FillRectangle(new(0, 0, 1920, 1080), new Color(0, 0, 0, 170));
        draw.FillRectangle(ResumePanel, new Color(22, 32, 38));
        draw.DrawRectangle(ResumePanel, 2, new Color(103, 146, 148));
        draw.DrawFittedText("リーグを繰り返す", new(565, 287, 780, 60), Color.White, .68f);
        draw.DrawDynamicText(target?.Reservation.Game ?? "", new(565, 350, 780, 36), Accent, .47f);
        DrawMinuteSetting(draw, mouse, 500, "リーグ間の待ち時間（分）", repetitionDelay, 0);
        draw.DrawFittedText("待ち時間のあと、次の対局枠から始めます。", new(565, 580, 780, 44), Muted, .41f);
        cancelResume.Draw(mouse, draw);
        stopRepetition.IsEnabled = target?.Repetition is not null;
        stopRepetition.Draw(mouse, draw);
        saveRepetition.IsEnabled = target is not null;
        saveRepetition.Draw(mouse, draw);
    }

    private static Rectangle StepBounds(int y, int step) => new(960 + step * 74 + (step >= 2 ? 94 : 0), y, 64, 49);

    private void DrawResumePanel(KfwStationeryDrawingTools draw, Point mouse)
    {
        var target = rows.FirstOrDefault(row => row.Reservation.Id == resumeTarget);
        draw.FillRectangle(new(0, 0, 1920, 1080), new Color(0, 0, 0, 170));
        draw.FillRectangle(ResumePanel, new Color(22, 32, 38));
        draw.DrawRectangle(ResumePanel, 2, new Color(103, 146, 148));
        draw.DrawFittedText("再開の設定", new(565, 287, 780, 60), Color.White, .68f);
        draw.DrawDynamicText(target?.Reservation.Game ?? "", new(565, 350, 780, 36), Accent, .47f);
        keepTiming.Draw(mouse, draw);
        specifyTiming.Draw(mouse, draw);
        draw.DrawRectangle(new(customTiming ? 965 : 565, 398, 380, 55), 3, Accent);
        if (customTiming)
        {
            DrawMinuteSetting(draw, mouse, 500, "最初の対局まで（分）", firstDelay, 0);
            DrawMinuteSetting(draw, mouse, 580, "２局目以降の間隔（分）", intervalMinutes, 1);
            draw.DrawFittedText("初回を０分にすると、すぐに対局できます。", new(565, 652, 780, 44), Muted, .41f);
        }
        cancelResume.Draw(mouse, draw);
        confirmResume.IsEnabled = target?.CanResume == true;
        confirmResume.Draw(mouse, draw);
    }

    private static void DrawMinuteSetting(KfwStationeryDrawingTools draw, Point mouse, int y, string label, int value, int min)
    {
        draw.DrawFittedText(label, new(565, y, 370, 49), Color.White, .5f);
        draw.DrawFittedText(value.ToString(), new(1118, y, 80, 49), Accent, .55f);
        for (var step = 0; step < MinuteSteps.Length; step++)
        {
            var button = new Button(StepBounds(y, step), StepLabels[step], .45f)
            {
                IsEnabled = MinuteSteps[step] < 0 ? value > min : value < 1440,
            };
            button.Draw(mouse, draw);
        }
    }

    private static void DrawTransport(KfwStationeryDrawingTools draw, Point mouse, int y, Transport action, bool enabled)
    {
        var key = TransportBounds(y, action);
        var hot = enabled && key.Contains(mouse);
        draw.FillRectangle(new(key.X + 2, key.Y + 4, key.Width, key.Height), new Color(10, 15, 18));
        draw.FillRectangle(key, enabled ? new Color(62, 83, 86) : new Color(35, 45, 49));
        draw.DrawRectangle(key, 2, hot ? Accent : new Color(94, 115, 116));
        if (enabled) draw.FillRectangle(new(key.X + 3, key.Y + 3, key.Width - 6, 3), new Color(147, 169, 169));
        var ink = enabled ? new Color(228, 250, 238) : new Color(112, 129, 130);
        var center = key.Center;
        switch (action)
        {
            case Transport.Resume:
                for (var x = 0; x < 22; x++)
                {
                    var halfHeight = (22 - x) * 12 / 22;
                    draw.FillRectangle(new(center.X - 9 + x, center.Y - halfHeight, 1, 2 * halfHeight + 1), ink);
                }
                break;
            case Transport.Pause:
                draw.FillRectangle(new(center.X - 10, center.Y - 12, 7, 24), ink);
                draw.FillRectangle(new(center.X + 3, center.Y - 12, 7, 24), ink);
                break;
            case Transport.Exclude:
                draw.FillRectangle(new(center.X - 12, center.Y - 12, 24, 5), ink);
                for (var offset = 0; offset < 14; offset++)
                {
                    var halfWidth = (14 - offset) * 12 / 14;
                    draw.FillRectangle(new(center.X - halfWidth, center.Y - 2 + offset, 2 * halfWidth + 1, 1), ink);
                }
                break;
        }
    }

    internal static DateTimeOffset? NextStart(LeagueEventRow row, DateTimeOffset now)
    {
        if (!row.IsActive) return null;
        var item = row.Reservation;
        var state = row.Status;
        if (state?.Phase == LeagueEventPhase.Finished && row.Repetition is { } repetition)
            return LocalLeagueRun.NextRoundStart(item, state, repetition, row.Resume, now);
        if (row.Resume is { } request && request.Id != state?.ResumeId)
        {
            if (request.FirstDelayMinutes is { } delay) return request.RequestedAt.AddMinutes(delay);
            if (state?.ResumeId is not null)
                return item.RotatingHour ? LeagueHourRotation.NextSlot(item, now)
                    : LocalLeagueRun.NextAfter(state.Slot, now, item.Interval);
        }
        if (state?.Phase == LeagueEventPhase.Playing) return null;
        return state?.NextAt ?? state?.Slot ?? (item.RotatingHour
            ? LeagueHourRotation.NextSlot(item, now) : item.CreatedAt + item.Interval);
    }

    internal static string? ScheduleDifference(LeagueEventRow row, DateTimeOffset? nextStart,
        (LeagueEventRow Row, DateTimeOffset? Start)[] upcoming, DateTimeOffset now)
    {
        if (nextStart is not { } start || start <= now) return null;
        var previous = upcoming.Where(item => item.Row.Reservation.GameKey != row.Reservation.GameKey &&
                item.Start > now && item.Start < start)
            .OrderByDescending(item => item.Start)
            .FirstOrDefault();
        if (previous.Start is not { } earlier) return null;
        var difference = start - earlier;
        var offset = difference.TotalMinutes switch
        {
            < 1 => $"{Math.Ceiling(difference.TotalSeconds):0} 秒後",
            var minutes when difference.Ticks % TimeSpan.TicksPerMinute == 0 => $"{minutes:0} 分後",
            var minutes => $"約 {minutes:0} 分後",
        };
        return $"［{previous.Row.Reservation.Game}］の開始予定から {offset}";
    }

    private static string TimingDetails(LeagueEventRow row, DateTimeOffset? nextAt)
    {
        var next = nextAt is { } start ? $"開始予定 {start.ToLocalTime():MM/dd HH:mm:ss}" : "";
        if (row.Resume?.IntervalMinutes is not null) return next;
        var item = row.Reservation;
        var cadence = "";
        if (item.RotatingHour)
        {
            var minute = LeagueHourRotation.StartMinute(item);
            var windowMinutes = LeagueHourRotation.Window(item).TotalMinutes;
            cadence = $"開始枠 毎時 {minute:00} 分から {windowMinutes:0} 分間";
        }
        else if (item.Jitter > TimeSpan.Zero)
            cadence = $"ジッター ±{item.Jitter.TotalSeconds:0} 秒";
        return next.Length == 0 || cadence.Length == 0 ? next + cadence : $"{next} · {cadence}";
    }

    private static void DrawRow(KfwStationeryDrawingTools draw, Point mouse, LeagueEventRow row, int y,
        DateTimeOffset? nextAt, string? relativeStart, DateTimeOffset now)
    {
        var item = row.Reservation;
        var state = row.Status;
        draw.DrawDataRowFrame(new(180, y, 1520, RowHeight));
        draw.DrawDynamicText(item.Game, new(200, y + 8, 255, 38), Color.White, .5f);
        var interval = row.Resume?.IntervalMinutes ?? item.Interval.TotalMinutes;
        var cadence = $"基本 {interval:0} 分間隔";
        if (nextAt is { } start)
        {
            var remaining = (start - now).TotalMinutes;
            cadence += remaining switch
            {
                <= 0 => " · 開始待ち",
                < 1 => " · 次は 1 分以内",
                _ => $" · 次は {Math.Ceiling(remaining):0} 分後",
            };
        }
        draw.DrawFittedText(cadence, TimingBounds(y), Color.White, .45f);
        if (relativeStart is not null)
            draw.DrawDynamicText(relativeStart, new(990, y + 8, 444, 36), Muted, .40f);
        if (nextAt is { } scheduled)
        {
            var local = scheduled.ToLocalTime();
            var absoluteStart = scheduled > now
                ? $"順調なら {local:yyyy年M月d日 HH:mm} 開始予定"
                : $"予定時刻 {local:yyyy年M月d日 HH:mm}";
            draw.DrawFittedText(absoluteStart, new(990, y + 45, 444, 36), Color.White, .40f);
        }
        var activity = row.CanResume ? "一時停止中" : state?.Phase switch
        {
            LeagueEventPhase.Playing => "対局中",
            LeagueEventPhase.Error => "エラー",
            LeagueEventPhase.Finished => "リーグ完了",
            _ => "待機中",
        };
        draw.DrawFittedText(activity, new(990, y + 88, 155, 34), Accent, .43f);
        var fixture = state?.Phase == LeagueEventPhase.Finished ? null :
            LocalLeague.RoundRobin(item.Players, item.Reverse).ElementAtOrDefault(state?.ActiveIndex ?? 0);
        var detail = state?.Error ?? (fixture is null ? "" : $"{fixture.First.Name} — {fixture.Second.Name}");
        if (state?.LastFileIssue is { } issue)
            draw.DrawDynamicText(issue, new(200, y + 46, 775, 36), Color.Orange, .39f);
        bool hasError = RowError(row) is not null;
        draw.DrawDynamicText(detail, new(200, y + 88, hasError ? 510 : 775, 34), hasError ? Color.Orange : Color.White, .38f);
        if (hasError) RowErrorEditor(y).Draw(mouse, draw);
        var progress = $"完了 {state?.Completed ?? 0} 局";
        if (state is { Discarded: > 0 }) progress += $" · 破棄 {state.Discarded} 局";
        draw.DrawFittedText(progress, new(1155, y + 88, 279, 34), Muted, .38f);
        DrawTransport(draw, mouse, y, Transport.Resume, row.CanResume);
        DrawTransport(draw, mouse, y, Transport.Pause, row.IsActive);
        DrawTransport(draw, mouse, y, Transport.Exclude, true);
        if (item.RotatingHour)
        {
            var label = row.Repetition is { } repetition
                ? $"繰り返し ON · {repetition.DelayMinutes} 分" : "リーグを繰り返す";
            new Button(RepetitionBounds(y), label, .36f).Draw(mouse, draw);
        }
    }
}
