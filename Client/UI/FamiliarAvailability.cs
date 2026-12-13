namespace BloodAscendant.Client.UI;

// Keep the last server advertisement visible during refresh; callers disable controls while pending.
// Refusal, timeout, credential changes and disconnect invalidate it.
internal sealed class FamiliarAvailability
{
    private readonly long _timeout;
    private string? _pendingNonce;
    private long _started;
    private HashSet<int>? _prefabs;

    internal FamiliarAvailability(long timeoutTicks)
    {
        if (timeoutTicks <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutTicks));
        _timeout = timeoutTicks;
    }

    internal bool IsQuerying => _pendingNonce is not null;
    internal bool Advertised => _prefabs is not null;

    internal bool CanSummon(FamiliarCollectionEntry entry) =>
        _prefabs is not null && entry.Captured && _prefabs.Contains(entry.PrefabId);

    internal bool Supports(int prefabId) => _prefabs is not null && _prefabs.Contains(prefabId);

    internal bool CanDismiss => _prefabs is not null;

    internal void Begin(string nonce, long now)
    {
        _pendingNonce = nonce;
        _started = now;
    }

    internal bool Accept(string nonce, IReadOnlyCollection<int> prefabIds)
    {
        if (_pendingNonce is null || !string.Equals(_pendingNonce, nonce, StringComparison.Ordinal) ||
            prefabIds.Any(id => id == 0)) return false;
        _pendingNonce = null;
        _prefabs = new HashSet<int>(prefabIds);
        return true;
    }

    internal bool Reject(string nonce)
    {
        if (_pendingNonce is null || !string.Equals(_pendingNonce, nonce, StringComparison.Ordinal)) return false;
        Invalidate();
        return true;
    }

    internal bool Expire(long now)
    {
        if (_pendingNonce is null || now - _started < _timeout) return false;
        Invalidate();
        return true;
    }

    internal void Invalidate()
    {
        _pendingNonce = null;
        _started = 0;
        _prefabs = null;
    }
}