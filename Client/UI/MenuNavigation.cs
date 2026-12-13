namespace BloodAscendant.Client.UI;

internal enum MenuSection { Progression, Collection, Board, Settings }

internal static class MinimapControlLayout
{
    internal static bool TryPosition(float centerX, float nativeX, float nativeY, float scale,
        float screenWidth, float screenHeight, float iconSize, out float x, out float y)
    {
        x = y = 0;
        if (!float.IsFinite(centerX) || !float.IsFinite(nativeX) || !float.IsFinite(nativeY) ||
            !float.IsFinite(scale) || !float.IsFinite(screenWidth) || !float.IsFinite(screenHeight) ||
            !float.IsFinite(iconSize) || iconSize <= 0 || scale <= 0 || screenWidth <= 0 || screenHeight <= 0 ||
            centerX < 0 || centerX > screenWidth || nativeX < 0 || nativeX > screenWidth ||
            nativeY < 0 || nativeY > screenHeight)
            return false;
        double screenX = 2d * centerX - nativeX;
        double screenY = nativeY;
        double halfSize = iconSize / 2;
        if (screenX < halfSize || screenX > screenWidth - halfSize ||
            screenY < halfSize || screenY > screenHeight - halfSize) return false;
        x = (float)(screenX / scale);
        y = (float)(screenY / scale);
        return true;
    }
}

internal sealed class MenuNavigation
{
    private bool _eligible;
    private int _nativeMenu;
    private bool _openedFromHud;

    internal bool IsOpen { get; private set; }
    internal MenuSection Section { get; private set; } = MenuSection.Progression;
    internal bool LauncherVisible => _eligible && !IsOpen;

    // Returns true when a native menu change forced the window closed.
    internal bool UpdateNativeMenu(bool eligible, int nativeMenu)
    {
        bool close = IsOpen && (nativeMenu != _nativeMenu || (!_openedFromHud && !eligible));
        if (close) IsOpen = false;
        _eligible = eligible;
        _nativeMenu = nativeMenu;
        return close;
    }

    internal bool TryOpen()
    {
        if (!_eligible) return false;
        IsOpen = true;
        _openedFromHud = false;
        return true;
    }

    internal bool TryOpenHud(MenuSection section)
    {
        if (!Enum.IsDefined(section)) return false;
        IsOpen = true;
        Section = section;
        _openedFromHud = true;
        return true;
    }

    internal void Close()
    {
        IsOpen = false;
        _openedFromHud = false;
    }

    internal bool TrySelect(MenuSection section)
    {
        if (!IsOpen || !Enum.IsDefined(section)) return false;
        Section = section;
        return true;
    }

    internal void Reset()
    {
        _eligible = false;
        _nativeMenu = 0;
        _openedFromHud = false;
        IsOpen = false;
        Section = MenuSection.Progression;
    }
}