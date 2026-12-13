using System.Diagnostics;
using System.Security.Cryptography;
using BloodAscendant.Shared;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class SigilSync
{
    private static World? _world;
    private static bool _enabled;
    private static string? _credential;
    private static SigilAssembler? _assembler;
    private static string? _nonce;
    private static Func<string, string>? _deferred;
    private static bool _isAction;
    private static int _expectedPage;
    private static long _started;
    private static long _lastActivity;
    private static bool _interruptedAction;
    private const string UnknownAction = "SIGIL ACTION STATUS UNKNOWN\n\nThe change may have saved. Use REFRESH to check.";

    internal static bool IsPending => _assembler is not null || _deferred is not null;
    internal static bool CanRequest => _enabled && _credential is not null && !IsPending;
    internal static void SetWorld(World world) => _world = world;

    internal static void Enable()
    {
        _enabled = true;
        UpdateAvailability();
    }

    internal static void SetCredential(string? credential)
    {
        if (!string.Equals(_credential, credential, StringComparison.Ordinal) && IsPending)
        {
            bool uncertain = _interruptedAction || (_isAction && _assembler is not null);
            _interruptedAction = uncertain;
            ClearPending();
            _credential = credential;
            SigilPanel.Unavailable(uncertain ? UnknownAction :
                "SIGIL REQUEST CANCELED\n\nConnection verification changed. Refresh to retry.");
            return;
        }
        _credential = credential;
        UpdateAvailability();
    }

    private static void UpdateAvailability()
    {
        if (!_enabled) return;
        if (_interruptedAction)
        {
            SigilPanel.RefreshAvailability();
            return;
        }
        if (_credential is null)
            SigilPanel.Unavailable("SIGILS UNAVAILABLE\n\nConnection verification is not available in this client." +
                "\n\nAny interrupted change may have saved.");
        else
        {
            SigilPanel.Available();
            if (SigilPanel.IsVisible) Request(SigilPanel.Page);
            else if (BoardPanel.IsVisible) Request(0);
        }
    }

    internal static void Request(int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        Queue(nonce => SigilProtocol.CreateRequest(nonce, page, credential), page, false);
    }

    internal static void Equip(int slot, int? sigilId, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        Queue(nonce => SigilProtocol.CreateEquip(nonce, slot, sigilId, page, credential), page, true);
    }

    internal static void Upgrade(int sigilId, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        Queue(nonce => SigilProtocol.CreateUpgrade(nonce, sigilId, page, credential), page, true);
    }

    private static void Queue(Func<string, string> frame, int page, bool action)
    {
        _isAction = action;
        _expectedPage = page;
        SigilPanel.Pending(action);
        if (_lastActivity != 0 && Stopwatch.GetTimestamp() - _lastActivity < Stopwatch.Frequency / 4)
        {
            _deferred = frame;
            return;
        }
        Send(frame);
    }

    private static void Send(Func<string, string> frame)
    {
        try
        {
            string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
            ClientNetwork.Send(_world, frame(nonce));
            _assembler = new SigilAssembler(nonce);
            _nonce = nonce;
            _started = _lastActivity = Stopwatch.GetTimestamp();
        }
        catch (Exception exception)
        {
            bool action = _isAction;
            ClearPending();
            _interruptedAction |= action;
            Plugin.Instance.Log.LogError($"Could not send sigil request: {exception}");
            SigilPanel.Unavailable(_interruptedAction ? UnknownAction : "SIGILS UNAVAILABLE\n\nUse REFRESH to retry.");
        }
    }

    internal static void Receive(string message)
    {
        if (_assembler is null) return;
        try
        {
            if (!_assembler.TryAdd(message, out SigilSnapshotView? snapshot)) return;
            if (snapshot is null || snapshot.Page != _expectedPage)
                throw new InvalidDataException("Sigil response has the wrong page.");
            if (snapshot.Equipped.Count != 1)
                throw new InvalidDataException("The board requires exactly one glyph socket.");
            _lastActivity = Stopwatch.GetTimestamp();
            ClearPending();
            _interruptedAction = false;
            SigilPanel.SetSnapshot(snapshot);
        }
        catch (Exception exception)
        {
            bool action = _isAction;
            _lastActivity = Stopwatch.GetTimestamp();
            ClearPending();
            _interruptedAction |= action;
            Plugin.Instance.Log.LogError($"Could not read sigil response: {exception}");
            SigilPanel.Unavailable(_interruptedAction ? UnknownAction : "SIGIL RESPONSE INVALID\n\nUse REFRESH to retry.");
        }
    }

    internal static void ReceiveError(string message)
    {
        if (_assembler is null || !SigilProtocol.TryReadError(message, out string nonce, out string code) ||
            !string.Equals(nonce, _nonce, StringComparison.Ordinal)) return;
        bool action = _isAction;
        _lastActivity = Stopwatch.GetTimestamp();
        ClearPending();
        _interruptedAction |= action && code == "FAILED";
        Plugin.Instance.Log.LogWarning($"Sigil request failed: {code}.");
        SigilPanel.Unavailable(_interruptedAction ? UnknownAction : action
            ? "SIGIL ACTION NOT APPLIED\n\nUse REFRESH to check."
            : "SIGILS UNAVAILABLE\n\nUse REFRESH to retry.",
            !action && code == "REJECTED");
    }

    internal static void Update()
    {
        if (_deferred is not null && Stopwatch.GetTimestamp() - _lastActivity >= Stopwatch.Frequency / 4)
        {
            Func<string, string> frame = _deferred;
            _deferred = null;
            Send(frame);
        }
        if (_assembler is null || Stopwatch.GetTimestamp() - _started < 15 * Stopwatch.Frequency) return;
        bool action = _isAction;
        ClearPending();
        _interruptedAction |= action;
        Plugin.Instance.Log.LogWarning("Sigil synchronization timed out.");
        SigilPanel.Unavailable(_interruptedAction ? UnknownAction : "SIGIL REQUEST TIMED OUT\n\nUse REFRESH to retry.");
    }

    private static void ClearPending()
    {
        _assembler = null;
        _nonce = null;
        _deferred = null;
        _isAction = false;
        _expectedPage = 0;
        _started = 0;
    }

    internal static void Reset()
    {
        ClearPending();
        _world = null;
        _enabled = false;
        _credential = null;
        _lastActivity = 0;
        _interruptedAction = false;
    }
}
