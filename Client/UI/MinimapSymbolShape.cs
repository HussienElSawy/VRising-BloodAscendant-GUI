using static BloodAscendant.Client.UI.SymbolGeometry;

namespace BloodAscendant.Client.UI;

internal static class MinimapSymbolShape
{
    internal static bool Contains(MenuSection section, float x, float y) => section switch
    {
        MenuSection.Collection =>
            Ellipse(x, y, 12, 8, 4.8f, 3.6f) ||
            Ellipse(x, y, 6.8f, 14, 1.65f, 2) ||
            Ellipse(x, y, 10.3f, 16, 1.65f, 2) ||
            Ellipse(x, y, 13.7f, 16, 1.65f, 2) ||
            Ellipse(x, y, 17.2f, 14, 1.65f, 2),
        MenuSection.Board =>
            Line(x, y, 12, 19, 19, 12, 0.8f) ||
            Line(x, y, 19, 12, 12, 5, 0.8f) ||
            Line(x, y, 12, 5, 5, 12, 0.8f) ||
            Line(x, y, 5, 12, 12, 19, 0.8f) ||
            Line(x, y, 12, 6, 12, 18, 0.6f) ||
            Line(x, y, 6, 12, 18, 12, 0.6f) ||
            Ellipse(x, y, 12, 12, 2, 2) ||
            Ellipse(x, y, 12, 19, 1.5f, 1.5f) ||
            Ellipse(x, y, 19, 12, 1.5f, 1.5f) ||
            Ellipse(x, y, 12, 5, 1.5f, 1.5f) ||
            Ellipse(x, y, 5, 12, 1.5f, 1.5f),
        MenuSection.Settings => Gear(x, y),
        _ => false
    };

    private static bool Gear(float x, float y)
    {
        float dx = x - 12, dy = y - 12;
        float distance = dx * dx + dy * dy;
        return distance >= 9 && distance <= 81 &&
            (distance <= 49 || MathF.Cos(8 * MathF.Atan2(dy, dx)) >= 0.6f);
    }

}
