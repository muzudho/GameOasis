namespace KifuwarabeGo2026.GameOasis.Gui;

using KifuwarabeGo2026.GameOasis.Gui.Application;
using Microsoft.Xna.Framework;
using StationeryUI.MonoGame.Controls.Button;

public partial class Game1
{
    private readonly Button _messageEditorButton = new(new Rectangle(1100, 670, 270, 48), "エディターで開く", .37f);
    private readonly Button _updateErrorEditorButton = new(new Rectangle(935, 742, 270, 48), "エディターで開く", .37f);
    private string? _editorOpenError;
    private string? _editorErrorMessage;

    private void OpenMessageInEditor(string caption, string message)
    {
        _editorErrorMessage = message;
        _editorOpenError = ErrorDetailsText.Open(_desktopInstaller, caption, message);
    }

    private void DrawMessageEditorButton(Button button, string message, Point physicalMouse)
    {
        if (_presentationServices is null) return;
        var draw = _presentationServices.Stationery;
        draw.Begin();
        button.Draw(draw.ToVirtualPoint(physicalMouse), draw);
        if (_editorOpenError is { } error && _editorErrorMessage == message)
            draw.DrawDynamicText(error, new Rectangle(565, button.Bounds.Y, button.Bounds.X - 575, 48),
                new Color(255, 145, 130), .32f);
        draw.End();
    }
}