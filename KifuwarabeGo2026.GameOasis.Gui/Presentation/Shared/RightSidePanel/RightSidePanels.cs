namespace KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.RightSidePanel;

using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Application.Local.Playing;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.InitialPositionConcierge;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.BoardAndReview;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch.Intermission;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.LocalMatch.Play;
using KifuwarabeGo2026.Reference.PlayDomain.Go;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.BoardLens;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.PlayersComponent;
using StationeryUI.MonoGame.Controls.Headline;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls.Button;
using static KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.PopupTrendChart.PopupTrendChartScreenBounds;
using Microsoft.Xna.Framework;
using System;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.LiveBoardPreview;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.MoveTrendChart;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.PopupTrendChart;

public static class RightSidePanelLayout
{
    public static readonly Rectangle Bounds = new(1102, 78, 760, 924);
    public const int PrimaryValueX = 1328;
    public const int SecondaryValueX = 1560;
}

public static class RightSidePanelFrame
{
    public static void Draw(KfwStationeryDrawingTools drawingContext)
    {
        var renderer = drawingContext;
        var panel = RightSidePanelLayout.Bounds;
        renderer.FillRectangle(new Rectangle(panel.X + 16, panel.Y + 18, panel.Width, panel.Height), new Color(0, 0, 0, 120));
        renderer.FillRectangle(panel, new Color(21, 25, 32, 236));
        renderer.DrawRectangle(panel, 2, new Color(82, 111, 114));
    }
}

/// <summary>現在のアプリケーション状態に対応する右側パネルを選択して描画します。</summary>
public sealed class RightSidePanel
{
    public static RightSidePanel Default { get; } = new();
    private readonly InitialPositionConciergeRightSidePanel _initialPositionConcierge = new();

    private RightSidePanel()
    {
    }

    public void Draw(KfwStationeryDrawingTools drawingContext, MoveTrendChartRenderer moveTrendChartRenderer, GoAppSession session, Point mousePoint,
        LiveBoardPreviewModel? liveBoardPreview, InitialPositionConciergeView? initialPositionConcierge)
    {
        var renderer = drawingContext;
        RightSidePanelFrame.Draw(drawingContext);

        if (initialPositionConcierge is { IsVisible: true })
        {
            _initialPositionConcierge.Draw(drawingContext, initialPositionConcierge, mousePoint);
            return;
        }

        switch (session.CurrentMode.Kind)
        {
            case GoAppModeKind.Playing:
                LocalMatchPlayPage.Default.RightSidePanel.Draw(drawingContext, moveTrendChartRenderer, session, mousePoint);
                return;
            case GoAppModeKind.GameOver:
                BoardAndReviewScreen.Default.ReviewingRightSidePanel.Draw(drawingContext, moveTrendChartRenderer, session, mousePoint);
                return;
            case GoAppModeKind.BoardEditing:
                BoardAndReviewScreen.Default.BoardEditingRightSidePanel.Draw(drawingContext, session, mousePoint);
                return;
            case GoAppModeKind.VariationEditing:
                BoardAndReviewScreen.Default.VariationEditingRightSidePanel.Draw(drawingContext, session, mousePoint, liveBoardPreview);
                return;
            case GoAppModeKind.Reviewing:
                BoardAndReviewScreen.Default.ReviewingRightSidePanel.Draw(drawingContext, moveTrendChartRenderer, session, mousePoint);
                return;
        }

        if (session.UseKind == GoAppUseKind.LocalApps)
            LocalMatchIntermissionPage.Default.RightSidePanel.Draw(drawingContext, session, mousePoint);
        else
            LocalMatchScreen.Default.DrawSetup(drawingContext, LocalMatchSetupPresentation.Create(session), mousePoint);
    }
}

public sealed class LocalMatchPlayRightSidePanel
{
    public const int PlayersY = 140;

    private readonly BoardLensButtonStrip _boardLensButtons = new(1516, 800);
    private readonly Button _boardLensToggleButton = new(new Rectangle(1516, 800, 60, 60), "L", 0.32f);
    private readonly Button _boardLensPreviousButton = new(new Rectangle(1588, 800, 60, 60), "<J", 0.2624f);
    private readonly Button _boardLensNextButton = new(new Rectangle(1660, 800, 60, 60), "K>", 0.2624f);
    private readonly Button _boardLensExitButton = new(new Rectangle(1732, 800, 60, 60), "OFF/1", 0.2112f);

    public Button PassButton { get; } = new(new Rectangle(1144, 920, 320, 72), "PASS", 0.62f);
    public Button ResignButton { get; } = new(new Rectangle(1492, 920, 320, 72), "RESIGN", 0.62f);
    public Button CancelButton { get; } = new(new Rectangle(1144, 920, 668, 72), "CANCEL", 0.62f);

    internal BoardLensButton? GetBoardLensButtonHit(Point point, bool isLensEnabled) =>
        _boardLensButtons.GetHit(point, isLensEnabled);

    public void Draw(KfwStationeryDrawingTools drawingContext, MoveTrendChartRenderer moveTrendChartRenderer, GoAppSession session, Point mousePoint)
    {
        var renderer = drawingContext;
        renderer.DrawVerticalResultSection(new Rectangle(1144, 132, 668, 200), "PLAYERS", new Color(76, 91, 126));
        PlayersComponent.Default.DrawBothPlayers(drawingContext,
            1144,
            PlayersY,
            668,
            session.GetLocalPlayerName(GoStone.Black),
            session.GetLocalPlayerName(GoStone.White),
            session.BlackUsedTime,
            session.WhiteUsedTime,
            session.MainTime,
            session.BlackAgehama,
            session.WhiteAgehama,
            session.CurrentTurn,
            session.EngineErrorStone,
            mousePoint,
            minimal: true,
            blackLiveElapsed: session.BlackElapsedTime,
            whiteLiveElapsed: session.WhiteElapsedTime);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 344, 668, 110), "FACTS", new Color(66, 104, 116));
        renderer.DrawInfoStrip(1144, 363, "NEXT", GetMoveThinkingText(session));
        moveTrendChartRenderer.DrawLocal(drawingContext, session, mousePoint);
        renderer.DrawVerticalResultSection(new Rectangle(1144, 780, 668, 120), "REVIEW", new Color(76, 91, 126));
        DrawBoardLensButtons(drawingContext, session.IsRenParseDisplayEnabled, mousePoint);
        renderer.DrawVerticalResultSection(new Rectangle(1144, 916, 668, 76), "ACTION", new Color(91, 82, 105));

        if (session.CanAcceptHumanMove)
        {
            PassButton.Draw(mousePoint, drawingContext);
            ResignButton.Draw(mousePoint, drawingContext);
        }
        else
        {
            CancelButton.Draw(mousePoint, drawingContext);
        }
    }

    private static string GetMoveThinkingText(GoAppSession session)
    {
        var text = $"{session.NextMoveNumber}手目を思考中";
        return session.MoveLimit <= 0 ? text : $"{text} / {session.MoveLimit}";
    }

    private void DrawBoardLensButtons(KfwStationeryDrawingTools drawingContext, bool isLensEnabled, Point mousePoint)
    {
        drawingContext.DrawFittedText("BOARD LENS  [L] / [J] / [K] / [1]", new Rectangle(1164, 812, 316, 36), new Color(147, 201, 190), 0.26f);
        _boardLensToggleButton.IsSelected = isLensEnabled;
        _boardLensPreviousButton.IsEnabled = isLensEnabled;
        _boardLensNextButton.IsEnabled = isLensEnabled;
        _boardLensExitButton.IsEnabled = isLensEnabled;
        _boardLensToggleButton.Draw(mousePoint, drawingContext);
        _boardLensPreviousButton.Draw(mousePoint, drawingContext);
        _boardLensNextButton.Draw(mousePoint, drawingContext);
        _boardLensExitButton.Draw(mousePoint, drawingContext);
    }
}

public sealed class LocalMatchIntermissionRightSidePanel
{
    internal const int BlackEngineButtonY = 704;
    internal const int WhiteEngineButtonY = 808;

    public void Draw(KfwStationeryDrawingTools drawingContext, GoAppSession session, Point mousePoint) =>
        LocalMatchIntermissionPage.Default.DrawRightSidePanelContent(drawingContext, session, mousePoint);
}

public sealed class SgfAutoSaveCheckBox
{
    public void Draw(Rectangle bounds, GoAppSession session, Point mousePoint, KfwStationeryDrawingTools drawingContext)
    {
        var hovered = bounds.Contains(mousePoint);
        drawingContext.FillRectangle(bounds, hovered ? new Color(47, 65, 91, 230) : new Color(31, 45, 70, 220));
        drawingContext.DrawRectangle(bounds, 2, new Color(137, 160, 205));

        var checkBounds = new Rectangle(bounds.X + 12, bounds.Y + (bounds.Height - 28) / 2, 28, 28);
        drawingContext.FillRectangle(checkBounds, new Color(17, 24, 48, 245));
        drawingContext.DrawRectangle(checkBounds, 2, new Color(176, 194, 242));
        if (session.IsSgfAutoSaveEnabled)
        {
            drawingContext.DrawLine(new Vector2(checkBounds.X + 6, checkBounds.Y + 15), new Vector2(checkBounds.X + 12, checkBounds.Bottom - 7), 4, new Color(91, 218, 211));
            drawingContext.DrawLine(new Vector2(checkBounds.X + 12, checkBounds.Bottom - 7), new Vector2(checkBounds.Right - 5, checkBounds.Y + 6), 4, new Color(91, 218, 211));
        }

        var statusWidth = string.IsNullOrEmpty(session.SgfAutoSaveStatus) ? 0 : 116;
        drawingContext.DrawFittedText("AUTO SAVE",
            new Rectangle(checkBounds.Right + 10, bounds.Y + 6, bounds.Width - 60 - statusWidth, bounds.Height - 12),
            Color.White, 0.34f);
        if (statusWidth <= 0) return;
        var statusColor = session.SgfAutoSaveStatus == "AUTO SAVED"
            ? new Color(99, 223, 185)
            : new Color(255, 145, 151);
        drawingContext.DrawFittedText(session.SgfAutoSaveStatus,
            new Rectangle(bounds.Right - statusWidth - 8, bounds.Y + 6, statusWidth, bounds.Height - 12),
            statusColor, 0.28f);
    }
}

public sealed class BoardEditingRightSidePanel
{
    public void Draw(KfwStationeryDrawingTools drawingContext, GoAppSession session, Point mousePoint)
    {
        var renderer = drawingContext;
        var controls = BoardAndReviewScreen.Default.BoardEditing;
        controls.UpdateState(session.BoardEditingStone, session.CanUndoBoardEditing, session.CanRedoBoardEditing);
        new Headline("BOARD EDIT", new Vector2(1144, 136), new Color(255, 230, 160), 0.72f).Draw(drawingContext);
        controls.CancelButton.Draw(mousePoint, drawingContext);
        controls.AdoptButton.Draw(mousePoint, drawingContext);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 204, 668, 76), "BOARD", new Color(66, 104, 116));
        renderer.DrawResultRow(new Rectangle(1164, 208, 628, 60), "SIZE", $"{session.BoardSize} x {session.BoardSize}", new Color(62, 112, 105), Color.White);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 292, 668, 260), "EDIT", new Color(76, 91, 126));
        drawingContext.DrawResultLabel(new Rectangle(1164, 296, 628, 40), "STONE", new Color(76, 91, 126));
        controls.BlackButton.Draw(mousePoint, drawingContext);
        controls.WhiteButton.Draw(mousePoint, drawingContext);
        controls.EraseButton.Draw(mousePoint, drawingContext);

        drawingContext.DrawResultLabel(new Rectangle(1164, 414, 628, 40), "HISTORY", new Color(76, 91, 126));
        controls.UndoButton.Draw(mousePoint, drawingContext);
        controls.RedoButton.Draw(mousePoint, drawingContext);
        controls.ClearButton.Draw(mousePoint, drawingContext);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 564, 668, 220), "POSITION", new Color(62, 112, 105));
        renderer.DrawStoneCountStrip(session.BlackAgehama, session.WhiteAgehama, 584, showLeader: false, minimal: true);
        DrawCurrentStoneResultRow(drawingContext, new Rectangle(1164, 690, 628, 64), session);
    }

    private static void DrawCurrentStoneResultRow(KfwStationeryDrawingTools drawingContext, Rectangle bounds, GoAppSession session)
    {
        var renderer = drawingContext;
        drawingContext.DrawResultLabel(bounds, "RESULT", new Color(80, 48, 38));
        var difference = session.BlackStoneCount - session.WhiteStoneCount;
        if (difference == 0)
        {
            drawingContext.DrawText("EVEN",
                new Vector2(RightSidePanelLayout.PrimaryValueX, bounds.Center.Y - 14),
                new Color(99, 223, 185), 0.5f);
            return;
        }

        drawingContext.DrawStoneValue(RightSidePanelLayout.PrimaryValueX, bounds.Center.Y,
            $"+{Math.Abs(difference)}", difference > 0, new Color(99, 223, 185));
    }
}

public sealed class VariationEditingRightSidePanel
{
    // ========================================
    // 機能
    // ========================================

    public void Draw(KfwStationeryDrawingTools drawingContext, GoAppSession session, Point mousePoint, LiveBoardPreviewModel? preview)
    {
        var renderer = drawingContext;
        var controls = BoardAndReviewScreen.Default.VariationEditing;
        controls.UpdateState(session.VariationEditingStone, session.CanAdoptVariationPosition, session.CanUndoVariation);
        new Headline("ANALYSIS BOARD", new Vector2(1144, 136), new Color(42, 62, 68), 0.68f).Draw(drawingContext);
        controls.DiscardButton.Draw(mousePoint, drawingContext);
        if (session.CanAdoptVariationPosition)
            controls.AdoptButton.Draw(mousePoint, drawingContext);

        var informationWidth = preview is null ? 668 : 372;
        var informationRowWidth = preview is null ? 628 : 332;
        renderer.DrawVerticalResultSection(new Rectangle(1144, 204, informationWidth, 112), "EDITING", new Color(67, 112, 118));
        renderer.DrawResultRow(new Rectangle(1164, 210, informationRowWidth, 44), "SOURCE",
            session.HasVariationCustomPosition ? "CUSTOM POSITION" : $"MOVE {session.VariationSourceMoveIndex}",
            new Color(67, 112, 118), Color.White);
        renderer.DrawResultRow(new Rectangle(1164, 260, informationRowWidth, 44), "VARIATION",
            $"+{session.VariationMoveCount} MOVES", new Color(67, 112, 118), new Color(99, 223, 185));

        renderer.DrawVerticalResultSection(new Rectangle(1144, 332, informationWidth, 200), "POSITION", new Color(76, 91, 126));
        PlayersComponent.Default.DrawBothPlayers(drawingContext, 1144, 340, informationWidth,
            string.IsNullOrWhiteSpace(session.CurrentGameRecord.BlackPlayerName) ? "BLACK" : session.CurrentGameRecord.BlackPlayerName,
            string.IsNullOrWhiteSpace(session.CurrentGameRecord.WhitePlayerName) ? "WHITE" : session.CurrentGameRecord.WhitePlayerName,
            null, null, null, session.BlackAgehama, session.WhiteAgehama, session.CurrentTurn, minimal: true);

        if (preview is not null)
            DrawLiveBoardWipe(drawingContext, preview);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 548, 668, 112), "TOOL", new Color(67, 112, 118));
        controls.PlayButton.Draw(mousePoint, drawingContext);
        controls.BlackButton.Draw(mousePoint, drawingContext);
        controls.WhiteButton.Draw(mousePoint, drawingContext);
        controls.EraseButton.Draw(mousePoint, drawingContext);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 676, 668, 110), "HOW TO USE", new Color(86, 99, 104));
        drawingContext.DrawFittedText(
            "PLAY: LEGAL MOVES.  BLACK / WHITE / ERASE: EDIT THE POSITION DIRECTLY. THE ORIGINAL GAME IS NEVER CHANGED.",
            new Rectangle(1166, 690, 624, 78), new Color(218, 228, 226), 0.3f);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 802, 668, 74), "BOARD", new Color(76, 91, 126));
        controls.ClearButton.Draw(mousePoint, drawingContext);
        renderer.DrawButton(controls.BoardLensToggleBounds, "L",
            session.IsRenParseDisplayEnabled, mousePoint, true, 0.40f);
        renderer.DrawButton(controls.BoardLensPreviousBounds, "<J", false, mousePoint, session.IsRenParseDisplayEnabled, 0.25f);
        renderer.DrawButton(controls.BoardLensNextBounds, "K>", false, mousePoint, session.IsRenParseDisplayEnabled, 0.25f);
        renderer.DrawButton(controls.BoardLensExitBounds, "OFF/1", false, mousePoint, session.IsRenParseDisplayEnabled, 0.22f);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 916, 668, 76), "ACTION", new Color(91, 82, 105));
        controls.ExportSgfButton.Draw(mousePoint, drawingContext);
        controls.CommentButton.Draw(mousePoint, drawingContext);
        controls.UndoButton.Draw(mousePoint, drawingContext);
        controls.PassButton.Draw(mousePoint, drawingContext);
    }

    private static void DrawLiveBoardWipe(KfwStationeryDrawingTools drawingContext, LiveBoardPreviewModel preview)
    {
        var renderer = drawingContext;
        var bounds = BoardAndReviewScreen.Default.VariationEditing.LiveBoardBounds;
        drawingContext.FillRectangle(new Rectangle(bounds.X + 7, bounds.Y + 8, bounds.Width, bounds.Height), new Color(0, 0, 0, 95));
        drawingContext.FillRectangle(bounds, new Color(31, 43, 45));
        drawingContext.DrawRectangle(bounds, 3, new Color(91, 218, 211));
        drawingContext.DrawText($"CURRENT  MOVE {preview.MoveCount}", new Vector2(bounds.X + 12, bounds.Y + 8), new Color(91, 218, 211), 0.28f);

        var board = new Rectangle(bounds.X + 15, bounds.Y + 38, bounds.Width - 30, bounds.Height - 53);
        drawingContext.FillRectangle(board, new Color(221, 166, 82));
        drawingContext.DrawRectangle(board, 2, new Color(83, 55, 32));
        const float margin = 12f;
        var start = new Vector2(board.X + margin, board.Y + margin);
        var usable = board.Width - margin * 2f;
        var cell = preview.BoardSize <= 1 ? usable : usable / (preview.BoardSize - 1);
        var end = start + new Vector2(cell * (preview.BoardSize - 1), cell * (preview.BoardSize - 1));

        for (var index = 0; index < preview.BoardSize; index++)
        {
            var offset = cell * index;
            drawingContext.DrawLine(new Vector2(start.X + offset, start.Y), new Vector2(start.X + offset, end.Y), 1, new Color(55, 38, 25));
            drawingContext.DrawLine(new Vector2(start.X, start.Y + offset), new Vector2(end.X, start.Y + offset), 1, new Color(55, 38, 25));
        }

        var stoneRadius = Math.Max(3f, cell * 0.38f);
        for (var y = 0; y < preview.BoardSize; y++)
        for (var x = 0; x < preview.BoardSize; x++)
        {
            var stone = preview.GetStone(x, y);
            if (stone == GoStone.Empty) continue;
            drawingContext.DrawCircle(new Vector2(start.X + cell * x, start.Y + cell * y), stoneRadius,
                stone == GoStone.Black ? new Color(27, 31, 34) : new Color(247, 245, 237));
        }

        if (preview.LatestMove?.Point is not { } point) return;
        var center = new Vector2(start.X + cell * point.X, start.Y + cell * point.Y);
        var radius = stoneRadius + 2f;
        const int segments = 16;
        for (var index = 0; index < segments; index++)
        {
            var angleA = MathHelper.TwoPi * index / segments;
            var angleB = MathHelper.TwoPi * (index + 1) / segments;
            drawingContext.DrawLine(
                center + new Vector2(MathF.Cos(angleA), MathF.Sin(angleA)) * radius,
                center + new Vector2(MathF.Cos(angleB), MathF.Sin(angleB)) * radius,
                2, new Color(91, 218, 211));
        }
    }
}

public sealed class ReviewingRightSidePanel
{
    private readonly SgfAutoSaveCheckBox _sgfAutoSaveCheckBox = new();
    // ========================================
    // 機能
    // ========================================

    public int? GetStepButtonHit(Point point) =>
        PopupTrendChartScreen.Default.SeekButtonStrip.GetButtonHit(point);

    public void Draw(KfwStationeryDrawingTools drawingContext, MoveTrendChartRenderer moveTrendChartRenderer, GoAppSession session, Point mousePoint)
    {
        if (session.CurrentMode.Kind == GoAppModeKind.GameOver || session.IsReviewResultPosition)
        {
            DrawCompletedLocalGame(drawingContext, moveTrendChartRenderer, session, mousePoint);
            return;
        }

        var renderer = drawingContext;
        var controls = BoardAndReviewScreen.Default.Review;
        controls.UpdateBoardLensState(session.IsRenParseDisplayEnabled, session.IsMeasureBoardLens);
        new Headline("KIFU REVIEW", new Vector2(1144, 136), new Color(255, 230, 160), 0.72f).Draw(drawingContext);
        if (session.HasUnsavedReviewCommentChanges)
        {
            drawingContext.DrawFittedText("COMMENTS NOT SAVED TO FILE", controls.UnsavedCommentsNoticeBounds,
                new Color(255, 205, 112), 0.26f);
        }
        controls.BackToHomeButton.Draw(mousePoint, drawingContext);
        if (session.UseKind == GoAppUseKind.LocalPlay)
            controls.UsePositionButton.Draw(mousePoint, drawingContext);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 204, 668, 120), "RULES", new Color(66, 104, 116));
        renderer.DrawResultRow(new Rectangle(1164, 208, 628, 52), "BOARD", $"{session.BoardSize} x {session.BoardSize}", new Color(62, 112, 105), Color.White);
        renderer.DrawResultRow(new Rectangle(1164, 264, 628, 52), "KOMI", session.Komi.ToString("0.0"), new Color(62, 112, 105), Color.White);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 336, 668, 200), "PLAYERS", new Color(76, 91, 126));
        PlayersComponent.Default.DrawBothPlayers(drawingContext, 1144, 344, 668,
            session.ReviewBlackPlayerName, session.ReviewWhitePlayerName,
            session.ReviewBlackUsedTime, session.ReviewWhiteUsedTime, session.ReviewTimeLimit,
            session.BlackAgehama, session.WhiteAgehama, session.CurrentTurn, minimal: true,
            blackLiveElapsed: session.ReviewBlackUsedTime, whiteLiveElapsed: session.ReviewWhiteUsedTime);

        moveTrendChartRenderer.DrawReview(drawingContext, session, mousePoint);

        renderer.DrawVerticalResultSection(new Rectangle(1144, 850, 668, 142), "REVIEW", new Color(76, 91, 126));
        drawingContext.DrawResultLabel(new Rectangle(1164, 858, 468, 36),
            $"STEP {session.ReviewMoveIndex} / {session.ReviewMoveCount}", new Color(76, 91, 126));
        controls.BoardLensNextButton.Draw(mousePoint, drawingContext);
        controls.BoardLensPreviousButton.Draw(mousePoint, drawingContext);
        controls.BoardLensExitButton.Draw(mousePoint, drawingContext);
        controls.BoardLensButton.Draw(mousePoint, drawingContext);
        PopupTrendChartScreen.Default.SeekButtonStrip.Draw(
            drawingContext, session.ReviewTimelineIndex, session.ReviewTimelineMaximum, mousePoint);
        drawingContext.DrawFittedText(
            "[L] BOARD LENS    HOME/END    ARROWS: -/+1,10    PGDN/PGUP: -/+50",
            new Rectangle(1168, 950, 624, 24), new Color(147, 201, 190), 0.23f);
    }

    private void DrawCompletedLocalGame(KfwStationeryDrawingTools drawingContext,
        MoveTrendChartRenderer moveTrendChartRenderer, GoAppSession session, Point mousePoint)
    {
        var controls = BoardAndReviewScreen.Default.Review;
        var isCompletedGame = session.CurrentMode.Kind == GoAppModeKind.GameOver;
        var isResult = isCompletedGame ? session.IsLocalResultPosition : session.IsReviewResultPosition;
        new Headline(isResult ? "GAME RESULT" : "KIFU REVIEW", new Vector2(1144, 132),
            new Color(255, 230, 160), isResult ? 0.82f : 0.72f).Draw(drawingContext);
        controls.BackToHomeButton.Draw(mousePoint, drawingContext);
        if (isResult)
        {
            if (session.IsSgfAutoSaveAvailable)
                _sgfAutoSaveCheckBox.Draw(controls.ExportSgfButton.Bounds, session, mousePoint, drawingContext);
            else
                controls.ExportSgfButton.Draw(mousePoint, drawingContext);

            drawingContext.DrawText($"{session.PlayedMoveCount}手で終局", new Vector2(1144, 196),
                new Color(99, 223, 185), 0.52f);
            drawingContext.DrawVerticalResultSection(new Rectangle(1144, 236, 668, 128), "RESULT", new Color(80, 48, 38));
            drawingContext.DrawResultRow(new Rectangle(1164, 242, 628, 52), "RULES",
                isCompletedGame ? session.TournamentDisplayName : session.ReviewRuleName,
                new Color(39, 68, 65), Color.White);
            DrawResultRow(drawingContext, new Rectangle(1164, 300, 628, 52), session,
                isCompletedGame ? session.GameOverReason : session.ReviewResult);
        }
        else
        {
            drawingContext.DrawVerticalResultSection(new Rectangle(1144, 204, 668, 120), "RULES", new Color(66, 104, 116));
            drawingContext.DrawResultRow(new Rectangle(1164, 208, 628, 52), "BOARD", $"{session.BoardSize} x {session.BoardSize}", new Color(62, 112, 105), Color.White);
            drawingContext.DrawResultRow(new Rectangle(1164, 264, 628, 52), "KOMI", session.Komi.ToString("0.0"), new Color(62, 112, 105), Color.White);
        }

        moveTrendChartRenderer.DrawCompletedLocalGame(drawingContext, session, mousePoint, showComment: !isResult);
        drawingContext.DrawVerticalResultSection(new Rectangle(1144, 850, 668, 142),
            isResult ? "RESULT" : "REVIEW", new Color(76, 91, 126));
        drawingContext.DrawResultLabel(new Rectangle(1164, 858, 280, 36),
            isResult ? "RESULT" : $"STEP {session.LocalDisplayMoveIndex} / {session.CurrentGameRecord.Moves.Count}",
            new Color(76, 91, 126));
        var timelineIndex = isCompletedGame ? session.LocalReviewTimelineIndex : session.ReviewTimelineIndex;
        var timelineMaximum = isCompletedGame ? session.LocalReviewTimelineMaximum : session.ReviewTimelineMaximum;
        PopupTrendChartScreen.Default.SeekButtonStrip.Draw(
            drawingContext, timelineIndex, timelineMaximum, mousePoint);
        drawingContext.DrawFittedText(
            "HOME/END    ARROWS: -/+1,10    PGDN/PGUP: -/+50    END: RESULT",
            new Rectangle(1168, 950, 624, 24), new Color(147, 201, 190), 0.23f);
    }

    private static void DrawResultRow(KfwStationeryDrawingTools drawingContext, Rectangle bounds,
        GoAppSession session, string resultText)
    {
        drawingContext.DrawResultLabel(bounds, "RESULT", new Color(80, 48, 38));
        const string prefix = "PURE GO ";
        var result = string.IsNullOrWhiteSpace(resultText) ? "GAME OVER" : resultText;
        if (result.StartsWith(prefix, StringComparison.Ordinal)) result = result[prefix.Length..];
        var black = result.StartsWith("BLACK ", StringComparison.Ordinal);
        var white = result.StartsWith("WHITE ", StringComparison.Ordinal);
        if (black || white)
        {
            drawingContext.DrawStoneValue(RightSidePanelLayout.PrimaryValueX, bounds.Center.Y,
                result[6..], black, new Color(99, 223, 185));
            return;
        }
        drawingContext.DrawFittedText(result,
            new Rectangle(RightSidePanelLayout.PrimaryValueX, bounds.Y + 8, 448, bounds.Height - 16),
            new Color(99, 223, 185), 0.42f);
    }
}

public sealed class InitialPositionConciergeRightSidePanel
{
    public void Draw(KfwStationeryDrawingTools drawingContext, InitialPositionConciergeView view, Point mousePoint) =>
        InitialPositionConcierge.Default.Draw(drawingContext, view, mousePoint);
}
