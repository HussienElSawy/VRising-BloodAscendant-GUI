namespace BloodAscendant.Client.UI;

internal enum InterfaceHostAction { Ignore, Create }

// Decides when the interface is built: once per bound world, with throttled retries after failures.
// Additional canvases never rebuild a live interface; a destroyed interface is rebuilt on the next callback.
internal sealed class InterfaceHostState
{
    internal const float RetrySeconds = 30;

    private bool _attempted;
    private float _lastAttempt;

    internal bool Created { get; private set; }

    internal InterfaceHostAction OnCanvas(bool worldReady, bool sameWorld, bool hasCanvas, bool viewAlive, float now)
    {
        if (!worldReady || !sameWorld || !hasCanvas) return InterfaceHostAction.Ignore;
        if (Created && viewAlive) return InterfaceHostAction.Ignore;
        if (Created)
        {
            Created = false;
            _attempted = false;
        }
        if (_attempted && now - _lastAttempt < RetrySeconds) return InterfaceHostAction.Ignore;
        _attempted = true;
        _lastAttempt = now;
        return InterfaceHostAction.Create;
    }

    internal void Succeeded() => Created = true;

    internal void Failed() => Created = false;

    internal bool ShouldTick(bool viewAlive) => Created && viewAlive;

    internal void Reset()
    {
        Created = false;
        _attempted = false;
        _lastAttempt = 0;
    }
}