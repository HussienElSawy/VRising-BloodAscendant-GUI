namespace BloodAscendant.Client.UI;

internal readonly record struct HeaderArtworkBounds(float Left, float Bottom, float Right, float Top)
{
    internal float Width => Right - Left;
    internal float Height => Top - Bottom;
    internal float CenterX => (Left + Right) * 0.5f;
    internal float CenterY => (Bottom + Top) * 0.5f;

    internal static HeaderArtworkBounds FromCorners((float X, float Y) a, (float X, float Y) b,
        (float X, float Y) c, (float X, float Y) d) => new(
        MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X)),
        MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y)),
        MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X)),
        MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)));
}
