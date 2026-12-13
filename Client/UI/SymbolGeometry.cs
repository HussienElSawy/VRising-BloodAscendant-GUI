namespace BloodAscendant.Client.UI;

internal static class SymbolGeometry
{
    internal static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1;
    }

    internal static bool Line(float x, float y, float x1, float y1, float x2, float y2, float radius)
    {
        float dx = x2 - x1, dy = y2 - y1;
        float t = Math.Clamp(((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy), 0, 1);
        float px = x - (x1 + t * dx), py = y - (y1 + t * dy);
        return px * px + py * py <= radius * radius;
    }
}
