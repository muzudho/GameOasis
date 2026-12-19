namespace StationeryUI.MonoGame;

using Microsoft.Xna.Framework;
using StationeryUI.MonoGame.Controls.ActionBadge;
using StationeryUI.MonoGame.Controls.LinkUnderline;
using StationeryUI.MonoGame.Controls.Shared.Underline;

/// <summary>競技に共通するプレイヤー選択欄とハンドル入力欄を描画します。</summary>
public sealed class PlayerSelectorRenderer
{
    private readonly LinkUnderline _underline = new(
        new RoundUnderline { TopOffset = 2, Thickness = 5, Radius = 2 });

    public void DrawEntryField(KfwStationeryDrawingTools drawingContext, PlayerSelector selector, Point mousePoint,
        bool? black = null)
    {
        if (black.HasValue)
            drawingContext.DrawIconStone(new Vector2(selector.Bounds.X + 34, selector.Bounds.Center.Y), 13, black.Value);
        else
            drawingContext.DrawFittedText(selector.Label, selector.LabelBounds, UiLabel.TextColor, .38f);

        if (selector.IsComputer is { } isComputer)
            drawingContext.DrawPlayerRoleFaceIcon(new Vector2(selector.Bounds.X + 76, selector.Bounds.Center.Y), isComputer);
        var valueX = selector.Bounds.X + 184;
        var fieldBounds = new Rectangle(valueX, selector.Bounds.Y + 6,
            selector.Bounds.Right - valueX - 34, selector.Bounds.Height - 12);
        var hovered = selector.Enabled && selector.Bounds.Contains(mousePoint);
        var valueBounds = hovered ? fieldBounds with { Width = fieldBounds.Width - 122 } : fieldBounds;
        drawingContext.DrawDynamicText(selector.Value, valueBounds, Color.White, 0.42f);
        _underline.Bounds = fieldBounds;
        _underline.SetActionBadge(ActionBadgeComponent.Create("CHANGE", fieldBounds));
        _underline.UpdatePointer(selector.Enabled ? mousePoint : new Point(-1, -1));
        _underline.Draw(drawingContext);
    }

    public void DrawHandleField(KfwStationeryDrawingTools drawingContext, Point mousePoint,
        Rectangle labelBounds, Rectangle textBounds, string text, bool active,
        int selectionStart, int selectionLength, int caretIndex)
    {
        drawingContext.DrawFittedText("HANDLE", labelBounds, UiLabel.TextColor, 0.34f);
        var hovered = textBounds.Contains(mousePoint);
        drawingContext.DrawFittedText(text, textBounds, Color.White, 0.32f);
        drawingContext.FillRoundedRectangle(
            new Rectangle(textBounds.X, textBounds.Bottom + 2, textBounds.Width, 5),
            2,
            active ? new Color(147, 244, 200) : hovered ? new Color(185, 196, 255) : new Color(100, 110, 145));
        if (active)
        {
            drawingContext.DrawTextSelection(text, selectionStart, selectionLength, textBounds, 0.32f);
            drawingContext.DrawTextCaret(text, caretIndex, textBounds, 0.32f);
        }
        if (hovered && !active)
        {
            var hintBounds = new Rectangle(textBounds.Right - 76, textBounds.Bottom - 25, 70, 23);
            drawingContext.FillRoundedRectangle(hintBounds, 6, new Color(185, 196, 255));
            drawingContext.DrawCenteredFittedText("EDIT", hintBounds, new Color(15, 20, 31), 0.34f);
        }
    }
}
