using BloodAscendant.Shared;
using System.Text.RegularExpressions;
using System.Globalization;

namespace BloodAscendant.Client.UI;

internal sealed class ShardBossMenuState
{
    private const string VisibleLevelPattern = @"<[^>]*>|(?<level>(?<!\d)\d{1,3}(?!\d))";
    private string? _nonce;
    private long _deadline;
    private IReadOnlyList<ShardBossView>? _bosses;
    internal bool Ready => _bosses is not null;
    internal bool Pending => _nonce is not null;
    internal void Begin(string nonce, long now)
    { CollectionProtocol.ValidateNonce(nonce); _nonce = nonce; _deadline = now + 5000; }
    internal bool Expire(long now)
    { if (_nonce is null || now < _deadline) return false; _nonce = null; return true; }
    internal bool Receive(string text, long now)
    {
        if (_nonce is null || now >= _deadline ||
            !ShardBossProtocol.TryReadResponse(text, out string nonce, out var bosses) || nonce != _nonce) return false;
        _bosses = bosses;
        _nonce = null;
        return true;
    }
    internal ShardBossView? Find(int prefab) => _bosses?.SingleOrDefault(boss => boss.PrefabId == prefab);
    internal void Reset() { _nonce = null; _bosses = null; _deadline = 0; }
    internal static bool HasVisibleLevel(string text) =>
        Regex.Matches(text, VisibleLevelPattern, RegexOptions.None, TimeSpan.FromMilliseconds(20))
            .Cast<Match>().Any(match => match.Groups["level"].Success);
    internal static string LevelLabel(string original, int level)
    {
        if (level == 0) return original;
        bool replaced = false;
        return Regex.Replace(original, VisibleLevelPattern, match =>
        {
            if (replaced || !match.Groups["level"].Success) return match.Value;
            replaced = true;
            return level.ToString(CultureInfo.InvariantCulture);
        }, RegexOptions.None, TimeSpan.FromMilliseconds(20));
    }
}
