namespace KifuwarabeGo2026.GameOasis.Gui.Presentation;

using System;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StationeryUI.MonoGame;
using StationeryUI.Platform;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.HeadUpDisplay;

/// <summary>Owns drawing resources used by the lobby and its hosted screens.</summary>
internal sealed class LobbyPresentationServices : IDisposable
{
    public ScreenCanvas Canvas { get; }
    public RoundPlayerTokenRenderer Tokens { get; }
    public KfwStationeryDrawingTools Stationery { get; }
    public TitleScreenRenderer Title { get; }

    public LobbyPresentationServices(GraphicsDevice graphicsDevice, ContentManager content, ITextRasterizer textRasterizer,
        Func<KfwStationeryDrawingTools, string?, Rectangle, Color, bool>? drawRoomIcon = null)
    {
        Title = new TitleScreenRenderer(drawRoomIcon);
        Canvas = new ScreenCanvas(graphicsDevice, content);
        Tokens = new RoundPlayerTokenRenderer(graphicsDevice, Canvas.SoftCircle);
        Stationery = new KfwStationeryDrawingTools(Canvas, textRasterizer,
            (center, radius, dark) => Tokens.Draw(Canvas.SpriteBatch, center, radius, dark),
            () => HeadUpDisplayComponent.Default.StickyNoteScreen)
        {
            GameOasisLogo = content.Load<Texture2D>("Brand/GameOasisLogo"),
        };
    }

    public void Dispose()
    {
        Stationery.Dispose();
        Tokens.Dispose();
        Canvas.Dispose();
    }
}
