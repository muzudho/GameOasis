namespace StationeryUI.MonoGame;

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

/// <summary>Renders the light and dark round player tokens used in shared controls.</summary>
public sealed class RoundPlayerTokenRenderer : IDisposable
{
    private readonly Texture2D _light;
    private readonly Texture2D _dark;
    private readonly Texture2D _softCircle;

    public RoundPlayerTokenRenderer(GraphicsDevice graphicsDevice, Texture2D softCircle)
    {
        _softCircle = softCircle;
        _light = CreateTokenTexture(graphicsDevice, 128, lightToken: true);
        _dark = CreateTokenTexture(graphicsDevice, 128, lightToken: false);
    }

    public void Draw(SpriteBatch spriteBatch, Vector2 center, float radius, bool dark)
    {
        var size = (int)(radius * 2);
        var destination = new Rectangle((int)(center.X - radius), (int)(center.Y - radius), size, size);
        spriteBatch.Draw(_softCircle, new Rectangle(destination.X + 7, destination.Y + 10, destination.Width, destination.Height), new Color(0, 0, 0, 110));
        DrawSurface(spriteBatch, destination, dark);
    }

    public void DrawSurface(SpriteBatch spriteBatch, Rectangle destination, bool dark) =>
        spriteBatch.Draw(dark ? _dark : _light, destination, Color.White);

    public void Dispose()
    {
        _light.Dispose();
        _dark.Dispose();
    }

    private static Texture2D CreateTokenTexture(GraphicsDevice graphicsDevice, int size, bool lightToken) =>
        CreateTexture(graphicsDevice, size, size, (x, y) =>
        {
            var center = (size - 1) * 0.5f;
            var nx = (x - center) / center;
            var ny = (y - center) / center;
            var distance = MathF.Sqrt(nx * nx + ny * ny);
            if (distance > 0.96f)
                return Color.Transparent;

            var highlight = MathF.Max(0f, 1f - MathF.Sqrt((nx + 0.32f) * (nx + 0.32f) + (ny + 0.38f) * (ny + 0.38f)) * 2.2f);
            if (lightToken)
            {
                var value = (byte)MathHelper.Clamp(232 + highlight * 22 - distance * 22, 205, 255);
                var blue = (byte)MathHelper.Clamp(value - 10, 195, 245);
                return new Color(value, value, blue, (byte)255);
            }

            var baseValue = 18 + highlight * 72 - distance * 12;
            return new Color(
                (byte)MathHelper.Clamp(baseValue, 8, 92),
                (byte)MathHelper.Clamp(baseValue + 2, 9, 96),
                (byte)MathHelper.Clamp(baseValue + 7, 14, 105));
        });

    private static Texture2D CreateTexture(
        GraphicsDevice graphicsDevice,
        int width,
        int height,
        Func<int, int, Color> colorFactory)
    {
        var texture = new Texture2D(graphicsDevice, width, height);
        var colors = new Color[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            colors[y * width + x] = colorFactory(x, y);
        texture.SetData(colors);
        return texture;
    }
}
