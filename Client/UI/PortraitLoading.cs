namespace BloodAscendant.Client.UI;

internal enum PortraitStatus
{
    Loading,
    Loaded,
    Unavailable
}

internal static class PortraitText
{
    internal static string Label(PortraitStatus status, bool hasImage) =>
        hasImage ? "" : status == PortraitStatus.Unavailable ? "PORTRAIT\nUNAVAILABLE" : "LOADING\nPORTRAIT";
}

internal enum PortraitLoaderState
{
    Waiting,
    Ready,
    Unsupported
}

// Decides when the native UI asset loader may be bound or called. A missing loader system is retried
// because the client creates it after game data; repeated call failures disable portraits for the session.
internal sealed class PortraitLoaderGate
{
    internal const float BindRetrySeconds = 2;
    internal const float FailureRetrySeconds = 5;
    internal const int MaximumFailures = 3;

    private float _nextAttempt;
    private int _failures;

    internal PortraitLoaderState State { get; private set; }

    internal bool ShouldBind(float now) => State == PortraitLoaderState.Waiting && now >= _nextAttempt;

    internal void NotReady(float now) => _nextAttempt = now + BindRetrySeconds;

    internal void Bound() => State = PortraitLoaderState.Ready;

    internal void Unsupported() => State = PortraitLoaderState.Unsupported;

    internal void Succeeded() => _failures = 0;

    internal void Failed(float now)
    {
        if (State == PortraitLoaderState.Unsupported) return;
        if (++_failures >= MaximumFailures)
        {
            State = PortraitLoaderState.Unsupported;
            return;
        }
        State = PortraitLoaderState.Waiting;
        _nextAttempt = now + FailureRetrySeconds;
    }

    internal void Reset()
    {
        State = PortraitLoaderState.Waiting;
        _nextAttempt = 0;
        _failures = 0;
    }
}

// Tracks how long each portrait has been requested from the asynchronous loader without arriving.
internal sealed class PortraitWaits
{
    internal const float TimeoutSeconds = 15;

    private readonly Dictionary<int, float> _since = new();
    private readonly HashSet<int> _reported = new();

    internal PortraitStatus Observe(int prefabId, float now, bool loaded, out bool newlyTimedOut)
    {
        newlyTimedOut = false;
        if (loaded)
        {
            _since.Remove(prefabId);
            _reported.Remove(prefabId);
            return PortraitStatus.Loaded;
        }
        if (!_since.TryGetValue(prefabId, out float started))
        {
            _since[prefabId] = now;
            return PortraitStatus.Loading;
        }
        if (now - started < TimeoutSeconds) return PortraitStatus.Loading;
        newlyTimedOut = _reported.Add(prefabId);
        return PortraitStatus.Unavailable;
    }

    internal void Clear()
    {
        _since.Clear();
        _reported.Clear();
    }
}