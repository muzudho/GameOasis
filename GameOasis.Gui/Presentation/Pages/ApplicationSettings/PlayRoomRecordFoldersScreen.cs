namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.ApplicationSettings;

using System;
using System.Collections.Generic;
using global::GameOasis.Shared.GameRecords;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;
using StationeryUI.MonoGame.Controls.StickyNote;

internal sealed record PlayRoomRecordFolderRow(string Id, string Name, IReadOnlyList<GameRecordFolder> Folders, string? GameFolder = null)
{
    public string? LastUsedFolder { get; init; }
}

internal sealed class PlayRoomRecordFoldersScreen
{
    internal const int PageSize = 3;
    private const int LabelX = 264;
    private const int ValueX = 506;
    private const int ActionX = 1450;
    private const int FolderMenuPageSize = 5;
    private const int FolderOptionHeight = 52;
    private static readonly Color Ink = new(244, 238, 218);
    private static readonly Color Subdued = new(200, 211, 214);
    private static readonly Color Accent = new(99, 223, 185);

    internal readonly Button Back = new(new Rectangle(1516, 135, 140, 48), "BACK", 0.39f);
    internal readonly Button Help = new(new Rectangle(1346, 135, 154, 48), "使い方", 0.41f);
    internal readonly Button PrimaryRootButton = new(new Rectangle(1410, 236, 246, 44), "共通設定を変更", 0.36f);
    internal readonly Button Previous = new(new Rectangle(1250, 892, 190, 46), "前へ", 0.40f);
    internal readonly Button Next = new(new Rectangle(1450, 892, 206, 46), "次へ", 0.40f);
    internal readonly Button[] Browse = new Button[PageSize];
    internal readonly Button[] Clear = new Button[PageSize];
    internal readonly Button[] Mode = new Button[PageSize];
    internal readonly Button[] OpenFolder = new Button[PageSize];
    internal readonly Button[] OpenLastUsed = new Button[PageSize];

    private readonly Dictionary<string, int> _selected = new(StringComparer.Ordinal);
    private int? _openRow;
    private int _menuPage;
    internal bool IsHelpOpen { get; set; }

    internal PlayRoomRecordFoldersScreen()
    {
        for (var i = 0; i < PageSize; i++)
        {
            var y = RowTop(i);
            Browse[i] = new Button(new Rectangle(ActionX, y + 87, 206, 38), "フォルダーを設定", 0.36f);
            Clear[i] = new Button(new Rectangle(1350, y + 87, 90, 38), "解除", 0.37f);
            Mode[i] = new Button(new Rectangle(ActionX, y + 133, 206, 40), "変更", 0.42f);
            OpenFolder[i] = new Button(new Rectangle(ActionX, y + 43, 206, 38), "開く", 0.40f);
            OpenLastUsed[i] = new Button(new Rectangle(ActionX, y + 4, 206, 34), "使用実績を開く", 0.34f);
        }
    }

    private static int RowTop(int index) => 294 + index * 192;
    internal static Rectangle CommonFolderBounds => new(LabelX, 239, 1126, 38);
    internal static Rectangle ReportedFolderBounds(int index) => new(ValueX, RowTop(index) + 43, 925, 38);
    internal static Rectangle ConfiguredFolderBounds(int index) => new(ValueX, RowTop(index) + 87, 831, 38);

    internal void Reset()
    {
        _selected.Clear();
        _openRow = null;
        IsHelpOpen = false;
    }

    internal GameRecordFolder? SelectedFolder(PlayRoomRecordFolderRow row) =>
        row.Folders.Count == 0 ? null : row.Folders[SelectedIndex(row)];

    private int SelectedIndex(PlayRoomRecordFolderRow row) =>
        Math.Clamp(_selected.GetValueOrDefault(row.Id), 0, row.Folders.Count - 1);

    internal void OpenFolderMenu(PlayRoomRecordFolderRow row, int index)
    {
        _openRow = index;
        _menuPage = SelectedIndex(row) / FolderMenuPageSize;
    }

    internal bool HandleFolderMenuClick(Point point, IReadOnlyList<PlayRoomRecordFolderRow> rows, int page)
    {
        if (_openRow is not { } rowIndex)
            return false;

        var row = rows[page * PageSize + rowIndex];
        var (bounds, count, pageCount) = FolderMenuLayout(row, rowIndex);
        if (pageCount > 1 && _menuPage > 0 && MenuPrevious(bounds).Contains(point))
        {
            _menuPage--;
            return true;
        }
        if (pageCount > 1 && _menuPage + 1 < pageCount && MenuNext(bounds).Contains(point))
        {
            _menuPage++;
            return true;
        }
        for (var i = 0; i < count; i++)
            if (MenuOption(bounds, i).Contains(point))
            {
                _selected[row.Id] = _menuPage * FolderMenuPageSize + i;
                break;
            }

        _openRow = null;
        return true;
    }

    internal void Draw(KfwStationeryDrawingTools drawing, Point mousePosition,
        IReadOnlyList<PlayRoomRecordFolderRow> rows, int page, string primaryRoot,
        Func<PlayRoomRecordFolderRow, GameRecordStorage?> resolve,
        Func<string, string?> getOverride, bool canEdit, string message)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition);
        drawing.Begin();
        drawing.DrawBackground();
        var panel = new Rectangle(220, 100, 1480, 868);
        drawing.FillRectangle(new Rectangle(238, 120, 1480, 868), new Color(0, 0, 0, 130));
        drawing.FillRectangle(panel, new Color(21, 25, 32, 246));
        drawing.DrawRectangle(panel, 2, new Color(82, 111, 114));
        drawing.DrawText("棋譜保存サービス", new Vector2(LabelX, 127), Ink, 0.68f);
        Back.Draw(mouse, drawing);
        Help.Draw(mouse, drawing);
        drawing.DrawFittedText("ゲームオアシスのデフォルトの棋譜フォルダー", new Rectangle(LabelX, 190, 1140, 39), Accent, 0.44f);
        DrawFolderLink(drawing, mouse, primaryRoot, CommonFolderBounds);
        if (canEdit) PrimaryRootButton.Draw(mouse, drawing);

        for (var i = 0; i < PageSize && page * PageSize + i < rows.Count; i++)
        {
            var row = rows[page * PageSize + i];
            var y = RowTop(i);
            var storage = resolve(row);
            drawing.FillRectangle(new Rectangle(246, y, 1428, 181), new Color(30, 40, 48));
            drawing.DrawDynamicText(row.Name, new Rectangle(LabelX, y + 3,
                row.LastUsedFolder is null ? 1392 : ActionX - LabelX - 16, 40), Ink, 0.50f);
            if (row.LastUsedFolder is not null) OpenLastUsed[i].Draw(mouse, drawing);
            DrawLabel(drawing, "プレイルーム", ReportedFolderBounds(i));
            var selected = SelectedFolder(row);
            if (row.Folders.Count > 1)
            {
                var selector = ReportedFolderBounds(i);
                DrawPopupButton(drawing, mouse, selector, null);
                DrawFolderOption(drawing, selected!, new Rectangle(selector.X + 12, selector.Y, selector.Width - 52, selector.Height));
                var arrow = new Vector2(selector.Right - 22, selector.Center.Y);
                drawing.DrawLine(arrow + new Vector2(-6, -3), arrow + new Vector2(0, 3), 2, Ink);
                drawing.DrawLine(arrow + new Vector2(0, 3), arrow + new Vector2(6, -3), 2, Ink);
                OpenFolder[i].Draw(mouse, drawing);
            }
            else
                DrawFolderLink(drawing, mouse, selected?.Directory, ReportedFolderBounds(i));

            var method = new Rectangle(ValueX, y + 129, ActionX - ValueX - 18, 48);
            DrawLabel(drawing, "ゲームオアシス", ConfiguredFolderBounds(i));
            DrawLabel(drawing, "保存方法", method);
            DrawFolderLink(drawing, mouse, storage?.PrimaryDirectory, ConfiguredFolderBounds(i));
            DrawSaveMode(drawing, storage?.Mode, method);
            if (canEdit && storage is not null)
            {
                Browse[i].Draw(mouse, drawing);
                if (getOverride(row.Id) is not null) Clear[i].Draw(mouse, drawing);
                Mode[i].Draw(mouse, drawing);
            }
        }

        var pageCount = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
        if (page > 0) Previous.Draw(mouse, drawing);
        if (page + 1 < pageCount) Next.Draw(mouse, drawing);
        drawing.DrawText($"{page + 1} / {pageCount}", new Vector2(LabelX, 893), Subdued, 0.40f);
        if (!string.IsNullOrWhiteSpace(message))
            drawing.DrawDynamicText(message, new Rectangle(375, 892, 855, 48), new Color(255, 205, 140), 0.39f);

        if (_openRow is { } menuRow)
            DrawFolderMenu(drawing, mouse, rows[page * PageSize + menuRow], menuRow);
        else if (IsHelpOpen || Help.IsHit(mouse))
            drawing.DrawStickyNote(StickyNoteKind.RecordFolderHelp, new Vector2(Help.Bounds.Center.X, Help.Bounds.Bottom),
                Accent, new Color(116, 145, 178), "棋譜保存サービスの使い方",
                ["パスをクリックするとフォルダーを開きます。", "保存先が複数あるときは選んでから［開く］を押します。",
                 "保存方法の変更は次回の保存または起動時に反映します。"], bodyLineSpacing: 30);

        drawing.End();
    }

    private static void DrawLabel(KfwStationeryDrawingTools drawing, string label, Rectangle value) =>
        drawing.DrawFittedText(label, new Rectangle(LabelX, value.Y, ValueX - LabelX - 16, value.Height), Subdued, 0.43f);

    private static void DrawSaveMode(KfwStationeryDrawingTools drawing, GameRecordStorageMode? mode, Rectangle bounds)
    {
        if (mode == GameRecordStorageMode.GameOasisWithFallback)
        {
            drawing.DrawFittedText("ゲームオアシスの設定を使う。", new Rectangle(bounds.X, bounds.Y, bounds.Width, 26), Accent, 0.42f);
            drawing.DrawFittedText("書き込めないときはプレイルームにお任せする。",
                new Rectangle(bounds.X, bounds.Y + 24, bounds.Width, 26), Accent, 0.42f);
            return;
        }
        drawing.DrawFittedText(mode switch
        {
            GameRecordStorageMode.GameOasis => "ゲームオアシスの設定だけを使う。",
            GameRecordStorageMode.PlayRoom => "プレイルームにお任せする。",
            _ => "コントロールできません。プレイルームを確認してください。",
        }, bounds, mode is null ? Subdued : Accent, 0.42f);
    }

    private static void DrawFolderLink(KfwStationeryDrawingTools drawing, Point mouse, string? path, Rectangle bounds)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            drawing.DrawFittedText("未設定", bounds, Subdued, 0.42f);
            return;
        }
        var hovered = bounds.Contains(mouse);
        if (hovered) drawing.FillRectangle(bounds, new Color(42, 55, 63));
        drawing.DrawDynamicText(path, bounds, hovered ? Color.White : new Color(151, 218, 241), 0.31f);
    }

    private (Rectangle Bounds, int Count, int PageCount) FolderMenuLayout(PlayRoomRecordFolderRow row, int index)
    {
        var anchor = ReportedFolderBounds(index);
        var pageCount = (row.Folders.Count + FolderMenuPageSize - 1) / FolderMenuPageSize;
        var count = Math.Min(FolderMenuPageSize, row.Folders.Count - _menuPage * FolderMenuPageSize);
        var height = Math.Min(FolderMenuPageSize, row.Folders.Count) * FolderOptionHeight + (pageCount > 1 ? 40 : 0);
        var y = anchor.Bottom + height <= 882 ? anchor.Bottom : anchor.Top - height;
        return (new Rectangle(anchor.X, y, anchor.Width, height), count, pageCount);
    }

    private static Rectangle MenuOption(Rectangle menu, int index) =>
        new(menu.X + 1, menu.Y + 1 + index * FolderOptionHeight, menu.Width - 2, FolderOptionHeight - 1);
    private static Rectangle MenuPrevious(Rectangle menu) => new(menu.X + 10, menu.Bottom - 37, 120, 32);
    private static Rectangle MenuNext(Rectangle menu) => new(menu.Right - 130, menu.Bottom - 37, 120, 32);

    private void DrawFolderMenu(KfwStationeryDrawingTools drawing, Point mouse, PlayRoomRecordFolderRow row, int index)
    {
        var (bounds, count, pageCount) = FolderMenuLayout(row, index);
        drawing.FillRectangle(bounds, new Color(19, 27, 36));
        drawing.DrawRectangle(bounds, 2, new Color(108, 151, 162));
        for (var i = 0; i < count; i++)
        {
            var option = MenuOption(bounds, i);
            var item = _menuPage * FolderMenuPageSize + i;
            if (option.Contains(mouse) || item == SelectedIndex(row))
                drawing.FillRectangle(option, new Color(43, 68, 80));
            DrawFolderOption(drawing, row.Folders[item], new Rectangle(option.X + 12, option.Y, option.Width - 24, option.Height));
        }
        if (pageCount <= 1) return;
        if (_menuPage > 0) DrawPopupButton(drawing, mouse, MenuPrevious(bounds), "前へ");
        if (_menuPage + 1 < pageCount) DrawPopupButton(drawing, mouse, MenuNext(bounds), "次へ");
        drawing.DrawFittedText($"{_menuPage + 1} / {pageCount}", new Rectangle(bounds.Center.X - 42, bounds.Bottom - 37, 84, 32), Subdued, 0.36f);
    }

    private static void DrawFolderOption(KfwStationeryDrawingTools drawing, GameRecordFolder folder, Rectangle bounds)
    {
        drawing.DrawDynamicText(folder.Label, new Rectangle(bounds.X, bounds.Y, 188, bounds.Height), Ink, 0.39f);
        drawing.DrawDynamicText(folder.Directory, new Rectangle(bounds.X + 199, bounds.Y, bounds.Width - 199, bounds.Height),
            new Color(151, 218, 241), 0.31f);
    }

    private static void DrawPopupButton(KfwStationeryDrawingTools drawing, Point mouse, Rectangle bounds, string? label)
    {
        drawing.FillRectangle(bounds, bounds.Contains(mouse) ? new Color(44, 68, 80) : new Color(26, 37, 47));
        drawing.DrawRectangle(bounds, 1, new Color(108, 151, 162));
        if (label is not null)
            drawing.DrawFittedText(label, new Rectangle(bounds.X + 8, bounds.Y, bounds.Width - 16, bounds.Height), Ink, 0.37f);
    }
}
