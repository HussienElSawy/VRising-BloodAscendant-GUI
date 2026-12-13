using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal sealed class CredentialChallengeState
{
    private bool _enabled;
    private bool _connected;
    private string? _pending;
    private long _started;
    private long _lastAttempt = -CredentialHandshakeProtocol.MinimumIntervalMilliseconds;

    internal void Enable() => _enabled = true;
    internal void ConnectionEstablished() => _connected = true;

    internal bool CanBegin(long now) => _enabled && _connected && _pending is null &&
        now - _lastAttempt >= CredentialHandshakeProtocol.MinimumIntervalMilliseconds;

    internal bool TryBegin(string challenge, long now, out string request)
    {
        request = "";
        if (!CanBegin(now)) return false;
        request = CredentialHandshakeProtocol.CreateRequest(challenge);
        _pending = challenge;
        _started = _lastAttempt = now;
        return true;
    }

    internal void Cancel(string challenge)
    {
        if (string.Equals(_pending, challenge, StringComparison.Ordinal)) _pending = null;
    }

    internal bool TryReceive(string text, long now, out CredentialHandshakeReply reply)
    {
        reply = default;
        if (_pending is null || now - _started > CredentialHandshakeProtocol.MaximumAgeMilliseconds ||
            !CredentialHandshakeProtocol.TryReadReply(text, out CredentialHandshakeReply parsed) ||
            !string.Equals(parsed.Challenge, _pending, StringComparison.Ordinal))
            return false;
        _pending = null;
        reply = parsed;
        return true;
    }

    internal bool Expire(long now)
    {
        if (_pending is null || now - _started <= CredentialHandshakeProtocol.MaximumAgeMilliseconds) return false;
        _pending = null;
        return true;
    }

    internal void Reset()
    {
        _enabled = false;
        _connected = false;
        _pending = null;
        _started = 0;
        _lastAttempt = -CredentialHandshakeProtocol.MinimumIntervalMilliseconds;
    }
}
