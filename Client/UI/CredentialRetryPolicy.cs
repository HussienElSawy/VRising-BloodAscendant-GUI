namespace BloodAscendant.Client.UI;

// Schedules credential challenges. A challenge only asks the server to (re)bind the connection's existing
// credential and never carries a collection, board or sigil mutation, so retrying it cannot replay an
// action. Only explicit transient refusals (BUSY, UNAVAILABLE), unanswered challenges and local send
// failures are retried, with a bounded exponential backoff. A fresh budget opens when the server
// announces the feature again or, once per connection, when the local character first becomes ready.
internal sealed class CredentialRetryPolicy
{
    internal const int MaximumRetries = 5;
    internal const long FirstDelayMilliseconds = 1000;
    internal const long MaximumDelayMilliseconds = 16000;

    private bool _wanted;
    private long _retryAt;
    private int _retries;
    private bool _bound;
    private bool? _characterReady;
    private bool _readinessUsed;

    internal bool Exhausted { get; private set; }
    internal int Retries => _retries;

    internal static bool IsTransient(string error) => error is "BUSY" or "UNAVAILABLE";

    internal void Request()
    {
        _wanted = true;
        _retryAt = 0;
        _retries = 0;
        Exhausted = false;
    }

    internal bool ShouldAttempt(long now) => _wanted && now >= _retryAt;

    internal void Sent() => _wanted = false;

    internal void Bound()
    {
        _bound = true;
        _wanted = false;
        _retries = 0;
        Exhausted = false;
    }

    // Returns the delay before the next attempt, or null when no retry will be made.
    internal long? Failed(string error, long now) => IsTransient(error) ? Schedule(now) : Stop();

    internal long? Unanswered(long now) => Schedule(now);

    internal long? SendFailed(long now) => Schedule(now);

    // Repeated observations of the same state are ignored; only a not-ready to ready edge counts.
    internal bool ObserveCharacterReady(bool ready)
    {
        bool rising = ready && _characterReady == false;
        _characterReady = ready;
        if (!rising || _bound || _readinessUsed || (_wanted && !Exhausted)) return false;
        _readinessUsed = true;
        Request();
        return true;
    }

    internal void Reset()
    {
        _wanted = false;
        _retryAt = 0;
        _retries = 0;
        _bound = false;
        _characterReady = null;
        _readinessUsed = false;
        Exhausted = false;
    }

    private long? Schedule(long now)
    {
        if (_retries >= MaximumRetries)
        {
            _wanted = false;
            Exhausted = true;
            return null;
        }
        long delay = Math.Min(MaximumDelayMilliseconds, FirstDelayMilliseconds << _retries);
        _retries++;
        _retryAt = now + delay;
        _wanted = true;
        return delay;
    }

    private long? Stop()
    {
        _wanted = false;
        return null;
    }
}