namespace BloodAscendant.Client.UI;

// Re-reads saved state while a panel stays open so awards made after it was opened appear without reopening it.
internal sealed class PeriodicRefresh
{
    private readonly long _interval;
    private readonly int _maximumUnanswered;
    private long _lastAttempt;
    private int _unanswered;

    internal PeriodicRefresh(long interval, int maximumUnanswered)
    {
        if (interval <= 0) throw new ArgumentOutOfRangeException(nameof(interval));
        if (maximumUnanswered <= 0) throw new ArgumentOutOfRangeException(nameof(maximumUnanswered));
        _interval = interval;
        _maximumUnanswered = maximumUnanswered;
    }

    internal bool Paused => _unanswered >= _maximumUnanswered;

    internal bool Due(bool visible, bool canRequest, long now) =>
        visible && canRequest && !Paused && _lastAttempt != 0 && now - _lastAttempt >= _interval;

    internal void Attempted(long now)
    {
        _lastAttempt = now;
        if (_unanswered < _maximumUnanswered) _unanswered++;
    }

    internal void Succeeded() => _unanswered = 0;

    // An explicit open or refresh resumes automatic reads that stopped after repeated failures.
    internal void Resume() => _unanswered = 0;

    internal void Reset()
    {
        _lastAttempt = 0;
        _unanswered = 0;
    }
}