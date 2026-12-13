using System.Globalization;
using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal sealed class VbloodPowerState
{
    internal const string Name = "VBlood Shared Power";
    private int _basisPoints;
    private long _expires;

    internal void Set(int basisPoints, long now, long lifetime)
    {
        if (basisPoints != 0 && basisPoints is < 100 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(basisPoints));
        if (lifetime <= 0 || now > long.MaxValue - lifetime)
            throw new ArgumentOutOfRangeException(nameof(lifetime));
        _basisPoints = basisPoints;
        _expires = now + lifetime;
    }

    internal int Read(long now) => now < _expires ? _basisPoints : 0;
    internal void Clear() { _basisPoints = 0; _expires = 0; }
    internal string HudLabel(HudFamiliarState? familiar, long now)
    {
        if (now >= _expires || familiar is null or HudFamiliarState.Unavailable)
            return $"{Name}\nSyncing";
        if (familiar != HudFamiliarState.Active) return $"{Name}\nInactive";
        int bonus = Read(now);
        return bonus == 0 ? $"{Name}\nApplying..." :
            $"{Name}\n+{(bonus / 100d).ToString("0.##", CultureInfo.InvariantCulture)}% HP / PP / SP / MS";
    }
}
