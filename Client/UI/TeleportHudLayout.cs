using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal static class TeleportHudLayout
{
    internal const float Width = 184;
    internal const float Padding = 10;
    internal const float HeaderHeight = 24;
    internal const float FooterHeight = 36;
    internal const float RowHeight = 28;
    internal const float RowGap = 6;
    internal const float CompactScale = 0.8f;
    internal const float ClockGap = 20;
    internal const float MaximumHeight = 224;

    internal static float ContentHeight(int places) => places * RowHeight + Math.Max(0, places - 1) * RowGap;

    internal static bool TryClockBounds((float X, float Y) center, (float X, float Y) horizontal,
        (float X, float Y) vertical, out float left, out float bottom, out float top)
    {
        left = bottom = top = 0;
        double hx = (double)horizontal.X - center.X, hy = (double)horizontal.Y - center.Y;
        double vx = (double)vertical.X - center.X, vy = (double)vertical.Y - center.Y;
        if (hx * vy == hy * vx) return false;
        // Bound the circular artwork, not the rotating rectangle's inflated corners.
        float radiusX = (float)Math.Sqrt(hx * hx + vx * vx);
        float radiusY = (float)Math.Sqrt(hy * hy + vy * vy);
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) ||
            !float.IsFinite(radiusX) || !float.IsFinite(radiusY) || radiusX <= 0 || radiusY <= 0) return false;
        left = center.X - radiusX;
        bottom = center.Y - radiusY;
        top = center.Y + radiusY;
        return float.IsFinite(left) && float.IsFinite(bottom) && float.IsFinite(top);
    }

    internal static string StatusText(int cooldown, bool pending, bool failed, bool canTravel)
    {
        if (cooldown > 0)
        {
            string time = cooldown >= 3600
                ? FormattableString.Invariant($"{cooldown / 3600}:{cooldown / 60 % 60:00}:{cooldown % 60:00}")
                : FormattableString.Invariant($"{cooldown / 60:00}:{cooldown % 60:00}");
            return "CD " + time + (failed ? " / ERROR" : "");
        }
        return pending ? "PENDING" : failed ? "ERROR - SETTINGS" : canTravel ? "READY" : "UNAVAILABLE";
    }

    internal static bool TryPlace(float screenWidth, float screenHeight, float scale, float clockLeft, float clockBottom, float clockTop,
        int places, out float x, out float y, out float height)
    {
        x = y = height = 0;
        if (!float.IsFinite(scale) || scale <= 0 || !float.IsFinite(clockLeft) ||
            !float.IsFinite(clockBottom) || !float.IsFinite(clockTop) ||
            !float.IsFinite(screenWidth) || !float.IsFinite(screenHeight) ||
            screenWidth <= 0 || screenHeight <= 0 || clockLeft <= 0 || clockLeft > screenWidth ||
            clockBottom < 0 || clockBottom >= screenHeight || (clockTop + clockBottom) / 2 > screenHeight ||
            clockTop <= clockBottom ||
            places <= 0 || places > TeleportProtocol.MaximumSnapshotPlaces) return false;
        float right = clockLeft - ClockGap * scale;
        float fixedHeight = Padding * 2 + HeaderHeight + FooterHeight;
        float minimumBottom = Padding * scale;
        float maximumTop = screenHeight - Padding * scale;
        float available = (maximumTop - minimumBottom) / (scale * CompactScale);
        if (right - Width * CompactScale * scale < Padding * scale ||
            available < fixedHeight + RowHeight) return false;
        height = Math.Min(Math.Min(ContentHeight(places) + fixedHeight, MaximumHeight), available);
        float renderedHeight = height * CompactScale * scale;
        float top = Math.Min(maximumTop, Math.Max(minimumBottom + renderedHeight,
            (clockTop + clockBottom + renderedHeight) / 2));
        x = (right - screenWidth) / scale;
        y = (top - screenHeight) / scale;
        return true;
    }
}
