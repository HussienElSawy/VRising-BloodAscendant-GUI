namespace BloodAscendant.Client.UI;

// Emits a message only when a channel's state changes, with a per-channel cap to prevent log spam.
internal sealed class LifecycleDiagnostics
{
    private readonly Dictionary<string, string> _states = new();
    private readonly Dictionary<string, int> _counts = new();
    private readonly int _limit;

    internal LifecycleDiagnostics(int limit = 30)
    {
        if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
        _limit = limit;
    }

    internal string? Transition(string channel, string state)
    {
        if (_states.TryGetValue(channel, out string? previous) && previous == state) return null;
        _states[channel] = state;
        _counts.TryGetValue(channel, out int count);
        if (count > _limit) return null;
        _counts[channel] = ++count;
        return count > _limit
            ? $"[Diagnostics] {channel}: further changes suppressed after {_limit} messages."
            : $"[Diagnostics] {channel}: {state}";
    }

    internal void Clear(string channel) => _states.Remove(channel);
}