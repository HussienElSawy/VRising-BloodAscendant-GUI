using System.Security.Cryptography;
using System.Diagnostics;
using BloodAscendant.Shared;
using Unity.Entities;

namespace BloodAscendant.Client.UI;

internal static class CollectionSync
{
    private static World? _world;
    private static bool _enabled;
    private static string? _actionCredential;
    private static CollectionAssembler? _assembler;
    private static string? _nonce;
    private static FamiliarProgressAssembler? _familiarProgressAssembler;
    private static string? _familiarProgressNonce;
    private static HudSnapshotAssembler? _hudAssembler;
    private static string? _hudNonce;
    private static long _hudStarted, _lastHudAttempt;
    private static long _cooldownUntil;
    private static bool _cooldownWasActive;
    private static int _hudFailures;
    private static string? _statsNonce;
    private static long _statsStarted, _lastStatsAttempt;
    private static int _statsFailures;
    private static bool _preferenceKnown;
    private static int? _preferredPrefab;
    private static FamiliarProgressView? _preferredProgress;
    private static long _lastPreferenceAttempt;
    private static int _preferenceAttempts;
    private static long _familiarProgressStarted;
    private static bool _familiarProgressNeeded;
    private static long _started;
    private static long _lastSnapshot;
    private static bool _isAction;
    private static bool _unknownAction;
    private static bool _isFamiliarCommand;
    private static bool _unknownFamiliarCommand;
    private static bool _familiarDismiss;
    private static int? _familiarPrefab;
    private static Func<string, string>? _deferredAction;
    private static bool _deferredRead;
    private static bool _availabilityNeeded;
    private static bool _availabilityUnanswered;
    private static string? _availabilityNonce;
    internal static readonly FamiliarAvailability Availability = new(3 * Stopwatch.Frequency);
    private static int _availabilityRetries;
    internal static readonly PeriodicRefresh ProgressRefresh = new(5 * Stopwatch.Frequency, 3);
    private const string UnknownAction = "ACTION STATUS UNKNOWN\n\nThe change may have saved. Use REFRESH to check.";
    private const string UnknownFamiliar = "SUMMON STATUS UNKNOWN\n\nCheck your character in game; collection refresh cannot confirm an active familiar.";

    internal static bool IsPending => _assembler is not null || _deferredAction is not null || _deferredRead ||
        Availability.IsQuerying || _familiarProgressAssembler is not null || _hudAssembler is not null || _statsNonce is not null;
    internal static bool CanRequest => _enabled && !IsPending;
    internal static bool PreferenceKnown => _preferenceKnown;
    internal static int? PreferredPrefab => _preferredPrefab;
    internal static FamiliarProgressView? PreferredProgress => _preferredProgress;
    internal static bool PreferenceUnavailable => !_preferenceKnown && _preferenceAttempts >= 3 && !IsPending;
    internal static int CooldownSeconds
    {
        get
        {
            long remaining = _cooldownUntil - Stopwatch.GetTimestamp();
            return remaining <= 0 ? 0 : (int)Math.Ceiling((double)remaining / Stopwatch.Frequency);
        }
    }
    internal static bool CanSummonPreferred(int prefabId) =>
        _enabled && _preferenceKnown && _preferredPrefab == prefabId &&
        _actionCredential is not null && !IsPending && CooldownSeconds == 0 && Availability.Supports(prefabId);

    internal static void SetWorld(World world) => _world = world;

    internal static void Enable()
    {
        _enabled = true;
        FamiliarCollectionPanel.MarkSyncEnabled();
        if (_actionCredential is not null) FamiliarCollectionPanel.MarkActionsEnabled();
        ProgressionPanel.SyncAvailable();
    }

    internal static void SetCredential(string? credential)
    {
        if (!string.Equals(_actionCredential, credential, StringComparison.Ordinal) && _isAction)
        {
            bool sent = _assembler is not null;
            bool familiar = _isFamiliarCommand;
            _assembler = null;
            _nonce = null;
            _deferredAction = null;
            if (sent && _isFamiliarCommand) MarkFamiliarUnknown();
            _isAction = false;
            _isFamiliarCommand = false;
            _lastSnapshot = 0;
            _unknownAction |= sent && !familiar;
            FamiliarCollectionPanel.MarkSyncError(_unknownFamiliarCommand ? UnknownFamiliar : _unknownAction ? UnknownAction :
                "ACTION CANCELED\n\nConnection verification changed before the request was sent.");
            ProgressionPanel.Failed();
        }
        if (!string.Equals(_actionCredential, credential, StringComparison.Ordinal))
        {
            _statsNonce = null;
            _lastStatsAttempt = 0;
            _statsFailures = 0;
            ProgressionPanel.SetCharacterStats(null);
            _hudAssembler = null;
            _hudNonce = null;
            _lastHudAttempt = 0;
            _hudFailures = 0;
            _cooldownUntil = 0;
            _cooldownWasActive = false;
            HudProgressPanel.Unavailable();
            if (_familiarProgressAssembler is not null)
            {
                _familiarProgressAssembler = null;
                _familiarProgressNonce = null;
                _familiarProgressNeeded = credential is not null;
            }
            Availability.Invalidate();
            _availabilityNonce = null;
            _availabilityNeeded = credential is not null;
            _availabilityUnanswered = false;
            _availabilityRetries = 0;
        }
        _actionCredential = credential;
        FamiliarCollectionPanel.SetActionsEnabled(_enabled && credential is not null);
    }

    internal static void Request(bool force = false)
    {
        bool interruptedHud = InterruptHud();
        if (!_enabled || IsPending) return;
        // A user refresh may retry an availability query that an older server left unanswered.
        if (force)
        {
            _statsFailures = 0;
            _hudFailures = 0;
            _preferenceAttempts = 0;
            _availabilityUnanswered = false;
            _availabilityRetries = 0;
        }
        if (force) ProgressRefresh.Resume();
        if (interruptedHud || (_lastSnapshot != 0 && Stopwatch.GetTimestamp() - _lastSnapshot < Stopwatch.Frequency / 4))
        {
            if (force || interruptedHud)
            {
                _deferredRead = true;
                FamiliarCollectionPanel.MarkSyncLoading();
                ProgressionPanel.Loading();
            }
            return;
        }
        Send(nonce => CollectionProtocol.CreateRequest(nonce), false);
    }

    internal static void Select(int? prefabId)
    {
        if (_actionCredential is not string credential) return;
        SendAction(nonce => CollectionProtocol.CreateSelect(nonce, prefabId, credential), changesPreference: true);
    }

    internal static void Favorite(int prefabId, bool favorite)
    {
        if (_actionCredential is not string credential) return;
        SendAction(nonce => CollectionProtocol.CreateFavorite(nonce, prefabId, favorite, credential));
    }

    internal static void Summon(int prefabId)
    {
        if (_actionCredential is not string credential || prefabId == 0 || CooldownSeconds > 0 ||
            !Availability.Supports(prefabId)) return;
        SendAction(nonce => CollectionProtocol.CreateSummon(nonce, prefabId, credential), true, false, prefabId);
    }

    internal static void Dismiss()
    {
        if (_actionCredential is not string credential || !Availability.CanDismiss) return;
        SendAction(nonce => CollectionProtocol.CreateDismiss(nonce, credential), true, true, null);
    }

    private static void SendAction(Func<string, string> frame, bool familiar = false, bool dismiss = false,
        int? prefabId = null, bool changesPreference = false)
    {
        InterruptHud();
        if (!_enabled || IsPending) return;
        if (changesPreference)
        {
            _preferenceKnown = false;
            _preferredPrefab = null;
            _preferredProgress = null;
            _preferenceAttempts = 0;
            HudProgressPanel.PreferenceChanged();
        }
        _familiarDismiss = familiar && dismiss;
        _familiarPrefab = familiar ? prefabId : null;
        if (familiar) HudProgressPanel.ActionStatus("UPDATING FAMILIAR...");
        if (_lastSnapshot != 0 && Stopwatch.GetTimestamp() - _lastSnapshot < Stopwatch.Frequency / 4)
        {
            _isAction = true;
            _isFamiliarCommand = familiar;
            _deferredAction = frame;
            FamiliarCollectionPanel.MarkActionPending();
            ProgressionPanel.Loading();
            return;
        }
        Send(frame, true, familiar);
    }

    private static void Send(Func<string, string> frame, bool action, bool familiar = false)
    {
        if (!_enabled || IsPending) return;
        try
        {
            string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
            ClientNetwork.Send(_world, frame(nonce));
            _assembler = new CollectionAssembler(nonce);
            _nonce = nonce;
            _started = Stopwatch.GetTimestamp();
            ProgressRefresh.Attempted(_started);
            _isAction = action;
            _isFamiliarCommand = familiar;
            if (action) FamiliarCollectionPanel.MarkActionPending();
            else FamiliarCollectionPanel.MarkSyncLoading();
            ProgressionPanel.Loading();
        }
        catch (Exception exception)
        {
            _assembler = null;
            _nonce = null;
            _isAction = false;
            _isFamiliarCommand = false;
            _lastSnapshot = 0;
            if (action && familiar) MarkFamiliarUnknown();
            else _unknownAction |= action;
            Plugin.Instance.Log.LogError($"Could not request the familiar collection: {exception}");
            FamiliarCollectionPanel.MarkSyncError(_unknownFamiliarCommand ? UnknownFamiliar : _unknownAction ? UnknownAction : null);
            ProgressionPanel.Failed();
        }
    }

    internal static void Receive(string message)
    {
        if (_assembler is null || _isFamiliarCommand) return;
        try
        {
            if (!_assembler.TryAdd(message, out IReadOnlyList<CollectionItem>? snapshot)) return;
            IReadOnlyList<CollectionItem> items = snapshot ??
                throw new InvalidDataException("A completed collection response contained no snapshot.");
            ProgressionView? progression = _assembler.Progression;
            _assembler = null;
            _nonce = null;
            ProgressionPanel.SetProgress(progression);
            FamiliarCollectionPanel.SetEntries(items.Select(item => new FamiliarCollectionEntry(
                item.PrefabId, $"V Blood {item.PrefabId}", item.Captured, item.Favorite, item.Selected)).ToArray(), true);
            CollectionItem? selected = items.Where(item => item.Selected).Select(item => (CollectionItem?)item).SingleOrDefault();
            if (_preferredPrefab != selected?.PrefabId) _preferredProgress = null;
            _preferredPrefab = selected?.PrefabId;
            _preferenceKnown = true;
            _preferenceAttempts = 0;
            HudProgressPanel.PreferenceChanged();
            _familiarProgressNeeded = true;
            _lastSnapshot = Stopwatch.GetTimestamp();
            ProgressRefresh.Succeeded();
            _isAction = false;
            _unknownAction = false;
            _availabilityNeeded = _actionCredential is not null;
        }
        catch (Exception exception)
        {
            bool action = _isAction;
            _assembler = null;
            _nonce = null;
            _isAction = false;
            _lastSnapshot = 0;
            _unknownAction |= action;
            Plugin.Instance.Log.LogError($"Could not read the familiar collection response: {exception}");
            FamiliarCollectionPanel.MarkSyncError(_unknownFamiliarCommand ? UnknownFamiliar : _unknownAction ? UnknownAction : null);
            ProgressionPanel.Failed();
        }
    }

    internal static void ReceiveFamiliarProgress(string message)
    {
        if (_hudAssembler is not null)
        {
            ReceiveHud(message);
            return;
        }
        if (_familiarProgressAssembler is null) return;
        try
        {
            if (!_familiarProgressAssembler.TryAdd(message, out IReadOnlyList<FamiliarProgressView>? snapshot)) return;
            _familiarProgressAssembler = null;
            _familiarProgressNonce = null;
            _lastSnapshot = Stopwatch.GetTimestamp();
            FamiliarCollectionPanel.SetFamiliarProgress(snapshot!);
            _preferredProgress = snapshot!.Where(item => item.PrefabId == _preferredPrefab)
                .Select(item => (FamiliarProgressView?)item).SingleOrDefault();
            HudProgressPanel.PreferenceChanged();
        }
        catch (Exception exception)
        {
            _familiarProgressAssembler = null;
            _familiarProgressNonce = null;
            _lastSnapshot = Stopwatch.GetTimestamp();
            Plugin.Instance.Log.LogWarning($"Could not read familiar progression: {exception.Message}");
        }
    }

    // A receipt confirms the server-observed outcome when it was sent, not that the familiar remains active.
    internal static void ReceiveFamiliarReceipt(string message)
    {
        if (_assembler is null || !_isFamiliarCommand ||
            !CollectionProtocol.TryReadFamiliarReceipt(message, out string nonce, out int? prefabId) ||
            !FamiliarReceipts.Matches(_nonce, _familiarDismiss, _familiarPrefab, nonce, prefabId)) return;
        bool dismiss = _familiarDismiss;
        _assembler = null;
        _nonce = null;
        _isAction = false;
        _isFamiliarCommand = false;
        _familiarDismiss = false;
        _familiarPrefab = null;
        _unknownFamiliarCommand = false;
        _lastHudAttempt = 0;
        _hudFailures = 0;
        HudProgressPanel.ActionStatus("CHECKING FAMILIAR...");
        FamiliarCollectionPanel.SetFamiliarWarning(dismiss ? FamiliarReceipts.DismissAcknowledged : FamiliarReceipts.SummonAcknowledged);
        Request(true);
    }

    // An advertisement means only that the server will currently accept a summon attempt for these prefabs.
    internal static void ReceiveFamiliarAvailability(string message)
    {
        if (_availabilityNonce is null ||
            !CollectionProtocol.TryReadFamiliarAvailability(message, out string nonce, out int[] prefabIds) ||
            !string.Equals(nonce, _availabilityNonce, StringComparison.Ordinal) ||
            !Availability.Accept(nonce, prefabIds)) return;
        _availabilityNonce = null;
        _lastSnapshot = Stopwatch.GetTimestamp();
        FamiliarCollectionPanel.RefreshFamiliarControls();
    }

    internal static void ReceiveCooldown(string message)
    {
        if (!_enabled || !CollectionProtocol.TryReadFamiliarCooldown(message, out int milliseconds)) return;
        bool wasActive = CooldownSeconds > 0;
        _cooldownUntil = Stopwatch.GetTimestamp() + (long)Math.Ceiling(milliseconds * (double)Stopwatch.Frequency / 1000);
        _cooldownWasActive = milliseconds > 0;
        if (milliseconds > 0)
        {
            HudProgressPanel.FamiliarDied();
            if (!wasActive) _lastHudAttempt = 0;
        }
        FamiliarCollectionPanel.RefreshFamiliarControls();
    }

    private static void RequestCharacterStats()
    {
        _lastStatsAttempt = Stopwatch.GetTimestamp();
        try
        {
            string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
            ClientNetwork.Send(_world, CharacterStatsProtocol.CreateRequest(nonce));
            _statsNonce = nonce;
            _statsStarted = _lastStatsAttempt;
        }
        catch (Exception exception)
        {
            _statsFailures++;
            ProgressionPanel.SetCharacterStats(null);
            Plugin.Instance.Log.LogError($"Could not request live character stats: {exception}");
        }
    }

    internal static void ReceiveCharacterStats(string message)
    {
        if (_statsNonce is not string pending ||
            !message.StartsWith(CharacterStatsProtocol.ResponsePrefix + pending + "|", StringComparison.Ordinal)) return;
        if (!CharacterStatsProtocol.TryReadResponse(message, out _, out CharacterStatsView? view))
        {
            _statsNonce = null;
            _statsFailures++;
            ProgressionPanel.SetCharacterStats(null);
            Plugin.Instance.Log.LogWarning("Character stats response was invalid.");
            return;
        }
        _statsNonce = null;
        _statsFailures = 0;
        ProgressionPanel.SetCharacterStats(view);
    }

    internal static void ReceiveError(string message)
    {
        if (_statsNonce is not null && CollectionProtocol.TryReadError(message, out string statsNonce, out string statsError) &&
            string.Equals(statsNonce, _statsNonce, StringComparison.Ordinal))
        {
            _statsNonce = null;
            _statsFailures++;
            ProgressionPanel.SetCharacterStats(null);
            Plugin.Instance.Log.LogWarning($"Character stats request failed: {statsError}.");
            return;
        }
        if (_hudNonce is not null && CollectionProtocol.TryReadError(message, out string hudNonce, out string hudError) &&
            string.Equals(hudNonce, _hudNonce, StringComparison.Ordinal))
        {
            EndHudRequest();
            HudProgressPanel.Unavailable();
            Plugin.Instance.Log.LogWarning($"HUD progression request failed: {hudError}.");
            return;
        }
        if (_familiarProgressNonce is not null && CollectionProtocol.TryReadError(message, out string progressNonce, out string progressError) &&
            string.Equals(progressNonce, _familiarProgressNonce, StringComparison.Ordinal))
        {
            _familiarProgressAssembler = null;
            _familiarProgressNonce = null;
            _lastSnapshot = Stopwatch.GetTimestamp();
            Plugin.Instance.Log.LogWarning($"Familiar progression request failed: {progressError}.");
            return;
        }
        if (_availabilityNonce is not null && CollectionProtocol.TryReadError(message, out string queryNonce, out string availabilityError) &&
            Availability.Reject(queryNonce))
        {
            _availabilityNonce = null;
            _lastSnapshot = Stopwatch.GetTimestamp();
            if (availabilityError == "BUSY" && _availabilityRetries < 3)
            {
                _availabilityRetries++;
                _availabilityNeeded = true;
                _lastSnapshot += Stopwatch.Frequency;
            }
            else
            {
                _availabilityNeeded = false;
                _availabilityUnanswered = true;
                Plugin.Instance.Log.LogWarning($"Familiar availability refused: {availabilityError}. Use REFRESH to retry.");
            }
            FamiliarCollectionPanel.RefreshFamiliarControls();
            return;
        }
        if (_assembler is null || !CollectionProtocol.TryReadError(message, out string nonce, out string code) ||
            !string.Equals(nonce, _nonce, StringComparison.Ordinal)) return;
        bool action = _isAction;
        bool familiar = _isFamiliarCommand;
        if (familiar && code == "UNAVAILABLE") Availability.Invalidate();
        _assembler = null;
        _nonce = null;
        _isAction = false;
        _isFamiliarCommand = false;
        _lastSnapshot = 0;
        if (familiar && code == "FAILED") MarkFamiliarUnknown();
        else _unknownAction |= action && !familiar && code == "FAILED";
        if (familiar && code != "FAILED" && code != "COOLDOWN")
            HudProgressPanel.ActionStatus(code == "BUSY" ? "FAMILIAR NOT READY: RETRY" : $"FAMILIAR UPDATE FAILED: {code}");
        Plugin.Instance.Log.LogWarning($"Familiar collection request failed: {code}.");
        FamiliarCollectionPanel.MarkSyncError(_unknownFamiliarCommand ? UnknownFamiliar : _unknownAction ? UnknownAction :
            familiar && code == "COOLDOWN" ? "FAMILIAR ON COOLDOWN\n\nWait before summoning again." :
            familiar && code == "BUSY" ? "SUMMON TEMPORARILY BLOCKED\n\nRespawn or wait until your character and server are ready, then try again." :
            familiar && code == "UNAVAILABLE"
            ? "COMBAT FAMILIARS UNAVAILABLE\n\nSummoning and dismissing are not enabled on this server."
            : action
            ? "ACTION NOT APPLIED\n\nUse REFRESH to check."
            : null);
        ProgressionPanel.Failed();
    }

    internal static void Update()
    {
        if (_statsNonce is not null && (!ProgressionPanel.IsVisible ||
            Stopwatch.GetTimestamp() - _statsStarted >= 3 * Stopwatch.Frequency))
        {
            if (ProgressionPanel.IsVisible)
            {
                _statsFailures++;
                ProgressionPanel.SetCharacterStats(null);
                Plugin.Instance.Log.LogWarning("Character stats request timed out.");
            }
            _statsNonce = null;
        }
        if (_cooldownWasActive && CooldownSeconds == 0)
        {
            _cooldownWasActive = false;
            _cooldownUntil = 0;
            FamiliarCollectionPanel.RefreshFamiliarControls();
        }
        if (_hudAssembler is not null && Stopwatch.GetTimestamp() - _hudStarted >= 3 * Stopwatch.Frequency)
        {
            EndHudRequest();
            HudProgressPanel.Unavailable();
            Plugin.Instance.Log.LogWarning("HUD progression request timed out.");
        }
        if (_familiarProgressAssembler is not null &&
            Stopwatch.GetTimestamp() - _familiarProgressStarted >= 3 * Stopwatch.Frequency)
        {
            _familiarProgressAssembler = null;
            _familiarProgressNonce = null;
            _lastSnapshot = Stopwatch.GetTimestamp();
            Plugin.Instance.Log.LogWarning("Familiar progression is unavailable or timed out.");
        }
        if (Availability.Expire(Stopwatch.GetTimestamp()))
        {
            _availabilityNonce = null;
            _availabilityRetries = 0;
            _availabilityUnanswered = true;
            Plugin.Instance.Log.LogWarning("Familiar availability timed out. Use REFRESH to retry.");
            FamiliarCollectionPanel.RefreshFamiliarControls();
        }
        if (_availabilityNeeded && !_availabilityUnanswered && !IsPending &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
            QueryAvailability();
        if (_familiarProgressNeeded && !_availabilityUnanswered && _actionCredential is not null && !IsPending &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
            QueryFamiliarProgress();
        if (_deferredRead && Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
        {
            _deferredRead = false;
            Send(nonce => CollectionProtocol.CreateRequest(nonce), false);
        }
        if (_deferredAction is not null &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
        {
            Func<string, string> frame = _deferredAction;
            _deferredAction = null;
            Send(frame, true, _isFamiliarCommand);
        }
        if (ProgressRefresh.Due(ProgressionPanel.IsVisible, CanRequest, Stopwatch.GetTimestamp())) Request();
        if (ProgressionPanel.IsVisible && CanRequest && _lastSnapshot != 0 && _statsFailures < 3 &&
            Stopwatch.GetTimestamp() - _lastStatsAttempt >= Stopwatch.Frequency &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
            RequestCharacterStats();
        if (HudProgressPanel.NeedsPreference && CanRequest && _preferenceAttempts < 3 &&
            (_lastPreferenceAttempt == 0 || Stopwatch.GetTimestamp() - _lastPreferenceAttempt >= 10 * Stopwatch.Frequency) &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
        {
            _lastPreferenceAttempt = Stopwatch.GetTimestamp();
            _preferenceAttempts++;
            Send(nonce => CollectionProtocol.CreateRequest(nonce), false);
        }
        if (HudProgressPanel.IsVisible && _enabled && !IsPending &&
            _hudFailures < 3 && (_lastHudAttempt == 0 || Stopwatch.GetTimestamp() - _lastHudAttempt >= Stopwatch.Frequency) &&
            Stopwatch.GetTimestamp() - _lastSnapshot >= Stopwatch.Frequency / 4)
            QueryHud();
        if (_assembler is null || Stopwatch.GetTimestamp() - _started < 15 * Stopwatch.Frequency) return;
        bool action = _isAction;
        bool familiar = _isFamiliarCommand;
        _assembler = null;
        _nonce = null;
        _isAction = false;
        _isFamiliarCommand = false;
        _lastSnapshot = 0;
        if (action && familiar) MarkFamiliarUnknown();
        else _unknownAction |= action;
        Plugin.Instance.Log.LogWarning("Familiar collection synchronization timed out.");
        FamiliarCollectionPanel.MarkSyncError(_unknownFamiliarCommand ? UnknownFamiliar : _unknownAction ? UnknownAction : null);
        ProgressionPanel.Failed();
    }

    private static void QueryFamiliarProgress()
    {
        _familiarProgressNeeded = false;
        if (!_enabled) return;
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        try
        {
            ClientNetwork.Send(_world, FamiliarProgressProtocol.CreateRequest(nonce));
            _familiarProgressAssembler = new FamiliarProgressAssembler(nonce);
            _familiarProgressNonce = nonce;
            _familiarProgressStarted = Stopwatch.GetTimestamp();
        }
        catch (Exception exception)
        {
            Plugin.Instance.Log.LogWarning($"Could not request familiar progression: {exception.Message}");
        }
    }

    private static void QueryHud()
    {
        _lastHudAttempt = Stopwatch.GetTimestamp();
        _hudFailures++;
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        try
        {
            ClientNetwork.Send(_world, FamiliarProgressProtocol.CreateHudRequest(nonce));
            _hudAssembler = new HudSnapshotAssembler(nonce);
            _hudNonce = nonce;
            _hudStarted = _lastHudAttempt;
            FamiliarCollectionPanel.RefreshFamiliarControls();
        }
        catch (Exception exception)
        {
            HudProgressPanel.Unavailable();
            Plugin.Instance.Log.LogWarning($"Could not request HUD progression: {exception.Message}");
        }
    }

    internal static void ReceiveHud(string message)
    {
        if (_hudAssembler is null) return;
        try
        {
            if (!_hudAssembler.TryAdd(message, out HudStatusView status, out FamiliarProgressView? familiar)) return;
            EndHudRequest();
            _hudFailures = 0;
            if (CooldownSeconds > 0 && status.Familiar == HudFamiliarState.Active)
            {
                status = status with { Familiar = HudFamiliarState.None, PrefabId = null };
                familiar = null;
            }
            HudProgressPanel.SetSnapshot(status, familiar);
        }
        catch (Exception exception)
        {
            EndHudRequest();
            HudProgressPanel.Unavailable();
            Plugin.Instance.Log.LogWarning($"Could not read HUD progression: {exception.Message}");
        }
    }

    private static void EndHudRequest()
    {
        _hudAssembler = null;
        _hudNonce = null;
        _lastSnapshot = Stopwatch.GetTimestamp();
        FamiliarCollectionPanel.RefreshFamiliarControls();
    }

    private static bool InterruptHud()
    {
        if (_hudAssembler is null) return false;
        EndHudRequest();
        if (_hudFailures > 0) _hudFailures--;
        return true;
    }

    internal static void Reset()
    {
        _world = null;
        _enabled = false;
        _actionCredential = null;
        _assembler = null;
        _nonce = null;
        _familiarProgressAssembler = null;
        _familiarProgressNonce = null;
        _familiarProgressStarted = 0;
        _familiarProgressNeeded = false;
        _hudAssembler = null;
        _hudNonce = null;
        _hudStarted = _lastHudAttempt = 0;
        _cooldownUntil = 0;
        _cooldownWasActive = false;
        _hudFailures = 0;
        _statsNonce = null;
        _statsStarted = _lastStatsAttempt = 0;
        _statsFailures = 0;
        ProgressionPanel.SetCharacterStats(null);
        _preferenceKnown = false;
        _preferredPrefab = null;
        _preferredProgress = null;
        _lastPreferenceAttempt = 0;
        _preferenceAttempts = 0;
        HudProgressPanel.Unavailable();
        _started = 0;
        _lastSnapshot = 0;
        _isAction = false;
        _unknownAction = false;
        _isFamiliarCommand = false;
        _unknownFamiliarCommand = false;
        _familiarDismiss = false;
        _familiarPrefab = null;
        _deferredAction = null;
        _deferredRead = false;
        _availabilityNeeded = false;
        _availabilityUnanswered = false;
        _availabilityNonce = null;
        Availability.Invalidate();
        ProgressRefresh.Reset();
    }

    private static void QueryAvailability()
    {
        _availabilityNeeded = false;
        if (!_enabled || _actionCredential is not string credential) return;
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        Availability.Begin(nonce, Stopwatch.GetTimestamp());
        _availabilityNonce = nonce;
        try
        {
            ClientNetwork.Send(_world, CollectionProtocol.CreateFamiliarAvailabilityRequest(nonce, credential));
        }
        catch (Exception exception)
        {
            Availability.Invalidate();
            _availabilityNonce = null;
            Plugin.Instance.Log.LogWarning($"Could not query familiar availability: {exception.Message}");
        }
        FamiliarCollectionPanel.RefreshFamiliarControls();
    }

    private static void MarkFamiliarUnknown()
    {
        _unknownFamiliarCommand = true;
        HudProgressPanel.ActionStatus("FAMILIAR STATUS UNKNOWN");
        FamiliarCollectionPanel.SetFamiliarWarning("SUMMON STATUS UNKNOWN - CHECK IN GAME");
    }
}
