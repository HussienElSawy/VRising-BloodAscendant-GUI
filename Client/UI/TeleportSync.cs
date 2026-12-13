using System.Security.Cryptography;
using BloodAscendant.Shared;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class TeleportSync
{
    private static World? _world;
    private static string? _credential, _nonce;
    private static TeleportAction? _action, _queued;
    private static TeleportAssembler? _assembler;
    private static long _sent, _lastSent, _cooldownUntil;
    private static long _lastSnapshot;
    private static bool _refreshNeeded;
    internal static TeleportSnapshot? Snapshot { get; private set; }
    internal static string Status { get; private set; } = "Named teleports are unavailable. A compatible server and connection verification are required.";
    internal static bool HasError { get; private set; }
    internal static bool IsPending => _action is not null;
    internal static bool CanRequest => _credential is not null && !IsPending;
    internal static int Cooldown => (int)Math.Clamp((_cooldownUntil - Environment.TickCount64 + 999) / 1000, 0, 86400);
    internal static bool CanTravel => CanRequest && Cooldown == 0;
    internal static void SetWorld(World world) => _world = world;

    internal static void SetCredential(string? credential)
    {
        if (_credential == credential) return;
        bool uncertain = _nonce is not null && _action?.Kind != TeleportActionKind.View;
        ClearPending();
        _credential = credential;
        Snapshot = null;
        _refreshNeeded = false;
        _lastSnapshot = 0;
        _cooldownUntil = 0;
        HasError = uncertain;
        Status = uncertain ? "Previous teleport action may have completed. Refresh before retrying." :
            credential is null ? "The server has not enabled named teleports for this connection." : "Loading saved teleports...";
        if (credential is not null) Request(new(TeleportActionKind.View));
    }

    internal static void Request(TeleportAction action)
    {
        if (!CanRequest)
        {
            Status = IsPending ? "A teleport request is already pending." : "Teleport connection verification is unavailable.";
            HasError = true;
            return;
        }
        _action = _queued = action;
        HasError = false;
        Status = action.Kind == TeleportActionKind.Travel ? "Teleporting..." : "Updating saved teleports...";
        Update();
    }

    internal static void Update()
    {
        long now = Environment.TickCount64;
        if (CanRequest && (_refreshNeeded || _lastSnapshot != 0 && now - _lastSnapshot >= 30000))
        {
            _refreshNeeded = false;
            _lastSnapshot = now;
            Request(new(TeleportActionKind.View));
        }
        if (_queued is not null && now - _lastSent >= 300)
        {
            TeleportAction action = _queued;
            _queued = null;
            try
            {
                string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
                string frame = TeleportProtocol.CreateRequest(nonce, _credential
                    ?? throw new InvalidOperationException("Teleport credential was revoked."), action);
                _nonce = nonce;
                _assembler = new(nonce);
                _sent = _lastSent = now;
                ClientNetwork.Send(_world, frame);
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or Il2CppInterop.Runtime.Il2CppException)
            { Fail(exception, "Could not send the teleport request. It may have completed; refresh before retrying."); }
        }
        if (_assembler is not null && now - _sent >= 20000)
            Fail(new TimeoutException("Teleport request timed out."), "Teleport request timed out. It may have completed; refresh before retrying.");
    }

    internal static void Receive(string frame)
    {
        if (_assembler is null) return;
        try
        {
            if (!_assembler.TryAdd(frame, out TeleportSnapshot? snapshot) || snapshot is null) return;
            TeleportActionKind? kind = _action?.Kind;
            Snapshot = snapshot;
            _lastSnapshot = Environment.TickCount64;
            _cooldownUntil = Environment.TickCount64 + snapshot.CooldownSeconds * 1000L;
            ClearPending();
            HasError = false;
            Status = kind switch
            {
                TeleportActionKind.Save => "Place saved. Switch it ON under Show Teleports to add its minimap shortcut.",
                TeleportActionKind.Delete => "Saved place deleted.",
                TeleportActionKind.Travel => "Arrived at the saved place.",
                TeleportActionKind.Visibility => "Minimap visibility saved.",
                _ => "Saved teleports are up to date."
            };
        }
        catch (InvalidDataException exception)
        { Fail(exception, "Invalid teleport response. The action may have completed; refresh before retrying."); }
    }

    internal static void ReceiveError(string frame)
    {
        if (_nonce is null || !TeleportProtocol.TryReadError(frame, out string nonce, out string code) || nonce != _nonce) return;
        ClearPending();
        HasError = true;
        Status = code switch
        {
            "LIMIT" => "Your server-configured saved-place limit is reached. Delete a place to free a slot.",
            "DUPLICATE" => "You already have a place with that name. Choose a different name.",
            "MISSING" => "That saved place no longer exists. Refresh the list.",
            "COMBAT" => "You cannot save or use a teleport during combat.",
            "DEAD" => "A living, ready character is required.",
            "BLOCKED" => "Teleporting is blocked in this location, form or character state.",
            "COOLDOWN" => "Your teleport cooldown is still active. Refresh to check the remaining time.",
            "BUSY" => "The teleport service is busy. Try again shortly.",
            "UNAVAILABLE" => "The server's teleport service is unavailable. Reconnect if necessary.",
            "FORBIDDEN" => "Public destinations are managed by server administrators. You can only change their visibility.",
            _ => "Teleport action status is unknown. It may have completed; refresh before retrying."
        };
        Plugin.Instance.Log.LogWarning("Teleport request failed: " + code);
    }

    private static void Fail(Exception exception, string message)
    {
        ClearPending();
        HasError = true;
        Status = message;
        Plugin.Instance.Log.LogError($"Teleport synchronization failed: {exception}");
    }
    private static void ClearPending()
    { _action = _queued = null; _nonce = null; _assembler = null; _sent = 0; }
    internal static void Reset()
    {
        ClearPending();
        _credential = null;
        _world = null;
        Snapshot = null;
        _cooldownUntil = _lastSent = 0;
        _lastSnapshot = 0;
        _refreshNeeded = false;
        HasError = false;
        Status = "Named teleports are unavailable. A compatible server and connection verification are required.";
    }

    internal static void Invalidate()
    {
        if (_credential is not null) _refreshNeeded = true;
    }
}
