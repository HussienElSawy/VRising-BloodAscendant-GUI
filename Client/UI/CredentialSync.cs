using System.Security.Cryptography;
using BloodAscendant.Shared;
using ProjectM;
using Stunlock.Network;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class CredentialSync
{
    private const long ReadinessPollMilliseconds = 500;
    private static readonly CredentialChallengeState State = new();
    private static readonly CredentialRetryPolicy Retry = new();
    private static World? _world;
    private static bool _enabled;
    private static bool _warnedSend;
    private static bool _warnedReadiness;
    private static long _nextReadinessPoll;

    internal static void SetWorld(World world) => _world = world;
    internal static void ConnectionEstablished() => State.ConnectionEstablished();

    internal static void Enable()
    {
        if (!Plugin.Instance.EnableCredentialHandshake) return;
        State.Enable();
        _enabled = true;
        Retry.Request();
    }

    internal static void FeatureAnnounced()
    {
        if (_enabled) Retry.Request();
    }

    internal static void Update()
    {
        if (!_enabled || _world is null || !_world.IsCreated) return;
        long now = Environment.TickCount64;
        if (State.Expire(now))
        {
            long? delay = Retry.Unanswered(now);
            Plugin.Instance.Log.LogWarning(delay is long wait
                ? $"Credential challenge timed out; retry {Retry.Retries}/{CredentialRetryPolicy.MaximumRetries} in {wait / 1000.0:0.#} seconds."
                : "Credential challenge timed out; retries exhausted until the server announces again or the character becomes ready.");
        }
        ClientBootstrapSystem? bootstrap = _world.GetExistingSystemManaged<ClientBootstrapSystem>();
        if (bootstrap is null || bootstrap.ConnectionStatus is not
            (ClientConnectState.Connected or ClientConnectState.ConnectedWaitingForLoad)) return;
        ObserveCharacter(bootstrap, now);
        if (!Retry.ShouldAttempt(now) || !State.CanBegin(now)) return;
        string challenge = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        if (!State.TryBegin(challenge, now, out string request)) return;
        try
        {
            ClientNetwork.Send(_world, request);
            Retry.Sent();
            _warnedSend = false;
        }
        catch (Exception exception)
        {
            State.Cancel(challenge);
            Retry.SendFailed(now);
            if (!_warnedSend)
                Plugin.Instance.Log.LogWarning($"Could not send credential challenge: {exception.Message}");
            _warnedSend = true;
        }
    }

    // Character creation finishes after the connection is established; the server may refuse challenges
    // until then, so the first transition to a created character reopens the retry budget once.
    private static void ObserveCharacter(ClientBootstrapSystem bootstrap, long now)
    {
        if (now < _nextReadinessPoll) return;
        _nextReadinessPoll = now + ReadinessPollMilliseconds;
        try
        {
            bool ready = bootstrap.ConnectionStatus == ClientConnectState.Connected &&
                !ClientBootstrapSystem.GetShouldCreateCharacter(_world!.EntityManager);
            if (Retry.ObserveCharacterReady(ready))
                Plugin.Instance.Log.LogInfo("Character is ready; retrying the credential challenge.");
            _warnedReadiness = false;
        }
        catch (Exception exception)
        {
            if (!_warnedReadiness)
                Plugin.Instance.Log.LogWarning($"Could not read character creation state: {exception.Message}");
            _warnedReadiness = true;
        }
    }

    internal static void Receive(string text)
    {
        long now = Environment.TickCount64;
        if (!State.TryReceive(text, now, out CredentialHandshakeReply reply)) return;
        if (reply.Error.Length != 0)
        {
            long? delay = Retry.Failed(reply.Error, now);
            Plugin.Instance.Log.LogWarning(delay is long wait
                ? $"Credential challenge failed: {reply.Error}; retry {Retry.Retries}/{CredentialRetryPolicy.MaximumRetries} in {wait / 1000.0:0.#} seconds."
                : CredentialRetryPolicy.IsTransient(reply.Error)
                    ? $"Credential challenge failed: {reply.Error}; retries exhausted until the server announces again or the character becomes ready."
                    : $"Credential challenge failed: {reply.Error}; not retrying.");
            return;
        }
        Retry.Bound();
        CollectionSync.SetCredential(reply.Capabilities.HasFlag(CredentialCapabilities.CollectionActions)
            ? reply.Credential : null);
        BoardSync.SetCredential(reply.Capabilities.HasFlag(CredentialCapabilities.PassiveBoard)
            ? reply.Credential : null);
        SigilSync.SetCredential(reply.Capabilities.HasFlag(CredentialCapabilities.SigilInventory)
            ? reply.Credential : null);
        TeleportSync.SetCredential(reply.Capabilities.HasFlag(CredentialCapabilities.SavedTeleports)
            ? reply.Credential : null);
        if (reply.Capabilities.HasFlag(CredentialCapabilities.CollectionActions)) CollectionSync.Enable();
        if (reply.Capabilities.HasFlag(CredentialCapabilities.PassiveBoard)) BoardSync.Enable();
        if (reply.Capabilities.HasFlag(CredentialCapabilities.SigilInventory)) SigilSync.Enable();
    }

    internal static void Reset()
    {
        State.Reset();
        Retry.Reset();
        _world = null;
        _enabled = false;
        _warnedSend = false;
        _warnedReadiness = false;
        _nextReadinessPoll = 0;
    }
}