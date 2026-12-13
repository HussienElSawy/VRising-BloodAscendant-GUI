using System.Diagnostics;
using System.Security.Cryptography;
using BloodAscendant.Shared;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class BoardSync
{
    private static World? _world;
    private static bool _enabled;
    private static string? _credential;
    private static BoardAssembler? _assembler;
    private static BoardMapAssembler? _map;
    private static string? _nonce;
    private static Func<string, string>? _deferred;
    private static bool _isAction;
    private static int _expectedPage;
    private static long _started;
    private static long _lastSend;
    private static bool _interruptedAction;
    private const string UnknownAction = "BOARD CHANGE STATUS UNKNOWN\n\nThe change may have saved. Use REFRESH to check.";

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
            _map = null;
            _credential = credential;
            BoardPanel.Unavailable(uncertain ? UnknownAction :
                "PASSIVE BOARD REQUEST CANCELED\n\nConnection verification changed. Refresh to retry.");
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
            BoardPanel.RefreshAvailability();
            return;
        }
        if (_credential is null)
            BoardPanel.Unavailable("PASSIVE BOARD UNAVAILABLE\n\nConnection verification is not available in this client." +
                "\n\nAny interrupted board change may have saved.");
        else
        {
            BoardPanel.Available();
            if (BoardPanel.IsVisible) Request(BoardPanel.Page);
        }
    }

    internal static void Request(int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = page == 0 ? new BoardMapAssembler() : null;
        Queue(nonce => BoardProtocol.CreateRequest(nonce, page, credential), page, false);
    }

    internal static void Allocate(int nodeId, int page, int points = 1)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateAllocate(nonce, nodeId, page, credential, points), page, true);
    }

    internal static void Refund(int nodeId, int points, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateRefund(nonce, nodeId, points, page, credential), page, true);
    }

    internal static void ResetBoard(int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateRespec(nonce, page, credential), page, true);
    }

    internal static void SelectSkill(int skillId, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateSelectSkill(nonce, skillId, page, credential), page, true);
    }

    internal static void ClearSkill(BoardSkillSide side, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateClearSkill(nonce, side, page, credential), page, true);
    }

    internal static void TestSkill(int skillId, int page)
    {
        if (!_enabled || _credential is not string credential || IsPending) return;
        _map = null;
        Queue(nonce => BoardProtocol.CreateTestSkill(nonce, skillId, page, credential), page, true);
    }

    private static void Queue(Func<string, string> frame, int page, bool action)
    {
        _isAction = action;
        _expectedPage = page;
        BoardPanel.Pending(action);
        if (_lastSend != 0 && Stopwatch.GetTimestamp() - _lastSend < Stopwatch.Frequency / 4)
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
            _assembler = new BoardAssembler(nonce);
            _nonce = nonce;
            _started = _lastSend = Stopwatch.GetTimestamp();
        }
        catch (Exception exception)
        {
            bool action = _isAction;
            ClearPending();
            _map = null;
            _interruptedAction |= action;
            Plugin.Instance.Log.LogError($"Could not send passive board request: {exception}");
            BoardPanel.Unavailable(_interruptedAction ? UnknownAction : "PASSIVE BOARD UNAVAILABLE\n\nUse REFRESH to retry.");
        }
    }

    internal static void Receive(string message)
    {
        if (_assembler is null) return;
        bool action = _isAction;
        try
        {
            if (!_assembler.TryAdd(message, out BoardSnapshotView? snapshot)) return;
            if (snapshot is null || snapshot.Page != _expectedPage)
                throw new InvalidDataException("Passive board response has the wrong page.");
            _lastSend = Stopwatch.GetTimestamp();
            ClearPending();
            _interruptedAction = false;
            if (action && snapshot.TotalNodes <= BoardMapAssembler.MaximumMapNodes)
            {
                Request(0);
                return;
            }
            if (_map is not null && snapshot.TotalNodes <= BoardMapAssembler.MaximumMapNodes)
            {
                if (!_map.TryAdd(snapshot, out BoardSnapshotView? board))
                {
                    if (_credential is not string credential)
                        throw new InvalidOperationException("Board credentials changed while loading.");
                    int next = _map.NextPage;
                    Queue(nonce => BoardProtocol.CreateRequest(nonce, next, credential), next, false);
                    return;
                }
                snapshot = board!;
            }
            _map = null;
            BoardPanel.SetSnapshot(snapshot);
        }
        catch (Exception exception)
        {
            _lastSend = Stopwatch.GetTimestamp();
            ClearPending();
            _map = null;
            _interruptedAction |= action;
            Plugin.Instance.Log.LogError($"Could not read passive board response: {exception}");
            BoardPanel.Unavailable(_interruptedAction ? UnknownAction : "PASSIVE BOARD RESPONSE INVALID\n\nUse REFRESH to retry.");
        }
    }

    internal static void ReceiveError(string message)
    {
        if (_assembler is null || !BoardProtocol.TryReadError(message, out string nonce, out string code) ||
            !string.Equals(nonce, _nonce, StringComparison.Ordinal)) return;
        bool action = _isAction;
        _lastSend = Stopwatch.GetTimestamp();
        ClearPending();
        _map = null;
        _interruptedAction |= action && code == "FAILED";
        Plugin.Instance.Log.LogWarning($"Passive board request failed: {code}.");
        BoardPanel.Unavailable(code == "UNSUPPORTED_TEST"
            ? "BOSS SKILL TEST NOT AVAILABLE\n\nThis boss kit requires player-safe activation and cleanup. No cast was submitted. Use REFRESH to return."
            : _interruptedAction ? UnknownAction : action
            ? "BOARD CHANGE NOT APPLIED\n\nRefund dependent nodes first, or reset the board. Use REFRESH to check."
            : "PASSIVE BOARD UNAVAILABLE\n\nUse REFRESH to retry.",
            !action && code == "REJECTED");
    }

    internal static void Update()
    {
        if (_deferred is not null && Stopwatch.GetTimestamp() - _lastSend >= Stopwatch.Frequency / 4)
        {
            Func<string, string> frame = _deferred;
            _deferred = null;
            Send(frame);
        }
        if (_assembler is null || Stopwatch.GetTimestamp() - _started < 15 * Stopwatch.Frequency) return;
        bool action = _isAction;
        ClearPending();
        _map = null;
        _interruptedAction |= action;
        Plugin.Instance.Log.LogWarning("Passive board synchronization timed out.");
        BoardPanel.Unavailable(_interruptedAction ? UnknownAction : "PASSIVE BOARD TIMED OUT\n\nUse REFRESH to retry.");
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
        _map = null;
        _world = null;
        _enabled = false;
        _credential = null;
        _lastSend = 0;
        _interruptedAction = false;
    }
}
