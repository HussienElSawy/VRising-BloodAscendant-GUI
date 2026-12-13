using System.Diagnostics;
using System.Reflection;
using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class SyncChecks
{
    private const string Credential = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string Replacement = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    internal static void Run()
    {
        CollectionSync.Reset();
        CollectionSync.Enable();
        FutureTimestamp(typeof(CollectionSync), "_lastSnapshot");
        CollectionSync.Request(true);
        Check(CollectionSync.IsPending, "refresh should be deferred");
        CollectionSync.Reset();
        Check(!CollectionSync.IsPending, "reset must discard deferred refresh");
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == 0, "old refresh must not cross reconnect");

        CollectionSync.SetCredential(Credential);
        FutureTimestamp(typeof(CollectionSync), "_lastSnapshot");
        CollectionSync.Select(1);
        Check(CollectionSync.IsPending, "selection should be deferred");
        CollectionSync.SetCredential(Credential);
        Check(CollectionSync.IsPending, "unchanged credential must preserve pending action");
        CollectionSync.SetCredential(null);
        Check(!CollectionSync.IsPending && FamiliarCollectionPanel.Error!.Contains("CANCELED"),
            "credential revocation must cancel unsent action");
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == 0, "revoked deferred action must not send");

        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        CollectionSync.Select(1);
        Check(ClientNetwork.Frames.Count == 1, "selection should send");
        CollectionSync.SetCredential(null);
        Check(!CollectionSync.IsPending && FamiliarCollectionPanel.Error!.Contains("UNKNOWN"),
            "revoked sent action must be reported unknown");
        CollectionSync.Request(true);
        SetStartedInPast(typeof(CollectionSync));
        CollectionSync.Update();
        Check(FamiliarCollectionPanel.Error!.Contains("UNKNOWN"), "failed refresh must preserve unknown collection action");
        CollectionSync.Request(true);
        Check(CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out string nonce), "refresh should send a request");
        foreach (string part in CollectionProtocol.CreateParts(nonce, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, 0L);
        CollectionSync.Request(true);
        SetStartedInPast(typeof(CollectionSync));
        CollectionSync.Update();
        Check(FamiliarCollectionPanel.Error is null, "successful refresh must clear prior unknown outcome");

        CheckCredentialLifecycle(typeof(BoardSync), "_lastSend", BoardSync.Reset, BoardSync.Enable,
            BoardSync.SetCredential, () => BoardSync.Allocate(1, 0), () => BoardSync.Request(0), BoardSync.Update,
            () => BoardSync.IsPending, () => BoardSync.CanRequest, () => BoardPanel.Error,
            () => BoardPanel.AvailabilityRefreshes);
        CheckCredentialLifecycle(typeof(SigilSync), "_lastActivity", SigilSync.Reset, SigilSync.Enable,
            SigilSync.SetCredential, () => SigilSync.Upgrade(1, 0), () => SigilSync.Request(0), SigilSync.Update,
            () => SigilSync.IsPending, () => SigilSync.CanRequest, () => SigilPanel.Error,
            () => SigilPanel.AvailabilityRefreshes);
        CheckCollectionActions();
        CheckFamiliarCommands();
        CheckHudStatus();
        CheckHudInterruption();
        CheckPreferredProgress();
        CollectionSync.Reset();
        Console.WriteLine("Client sync reset and credential checks passed.");
    }

    private static void CheckPreferredProgress()
    {
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        CollectionSync.Select(-123);
        Check(CollectionProtocol.TryReadAction(ClientNetwork.Frames[^1], out string nonce, out _, out _),
            "selecting a preference sends the collection action");
        foreach (string part in CollectionProtocol.CreateParts(nonce,
            new[] { new CollectionItem(-123, true, false, true), new CollectionItem(-124, true, false, false) }))
            CollectionSync.Receive(part);
        Check(CollectionSync.PreferenceKnown && CollectionSync.PreferredPrefab == -123,
            "the HUD uses the confirmed preference");
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        Check(CollectionProtocol.TryReadFamiliarAvailabilityRequest(ClientNetwork.Frames[^1], out nonce, out _),
            "preference refresh requests summon availability");
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce, new[] { -123, -124 }));
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        Check(FamiliarProgressProtocol.TryReadRequest(ClientNetwork.Frames[^1], out nonce),
            "preference refresh requests familiar XP");
        var progress = new FamiliarProgressView(-123, 4, 25, 100);
        foreach (string part in FamiliarProgressProtocol.CreateParts(nonce, new[] { progress }))
            CollectionSync.ReceiveFamiliarProgress(part);
        Check(CollectionSync.PreferredProgress == progress, "preferred familiar XP follows the saved snapshot");
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Select(-124);
        Check(!CollectionSync.PreferenceKnown && CollectionSync.PreferredProgress is null,
            "changing preference invalidates the previous familiar and XP until confirmed");
        CollectionSync.Reset();
    }

    private static void CheckHudStatus()
    {
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        HudProgressPanel.IsVisible = true;
        CollectionSync.Enable();
        CollectionSync.Update();
        Check(CollectionSync.IsPending, "HUD must wait for a response");
        Check(FamiliarProgressProtocol.TryReadHudRequest(ClientNetwork.Frames[^1],
            out string nonce), "HUD must work without enabling collection actions");
        var progression = new ProgressionView(3, 90, 50, 100, 0, 100, 0, 100);
        var status = new HudStatusView(progression, HudFamiliarState.Active, -123,
            new HudSkillStatusView(25, 30, 15000, 3000, 8000, 8000, (1 << 24) | (1 << 29)));
        var familiar = new FamiliarProgressView(-123, 2, 20, 100);
        string part = FamiliarProgressProtocol.CreateParts(nonce, new[] { familiar })[0];
        CollectionSync.ReceiveFamiliarProgress(part);
        Check(HudProgressPanel.Status is null && CollectionSync.IsPending, "HUD must wait for active status");
        CollectionSync.ReceiveHud(FamiliarProgressProtocol.CreateHudStatus("FFFFFFFFFFFFFFFF", status));
        Check(HudProgressPanel.Status is null, "HUD must ignore unrelated response nonces");
        CollectionSync.ReceiveHud(FamiliarProgressProtocol.CreateHudStatus(nonce, status));
        Check(!CollectionSync.IsPending && HudProgressPanel.Status == status && HudProgressPanel.Progress == familiar,
            "HUD must publish matching active status and XP together");
        typeof(CollectionSync).GetField("_lastHudAttempt", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        Check(FamiliarProgressProtocol.TryReadHudRequest(ClientNetwork.Frames[^1], out nonce),
            "HUD should refresh");
        var gone = new HudStatusView(progression, HudFamiliarState.None, null);
        CollectionSync.ReceiveHud(FamiliarProgressProtocol.CreateHudStatus(nonce, gone));
        CollectionSync.ReceiveFamiliarProgress(FamiliarProgressProtocol.CreateParts(nonce, Array.Empty<FamiliarProgressView>())[0]);
        Check(HudProgressPanel.Status == gone && HudProgressPanel.Progress is null,
            "an absent familiar must replace the previously active familiar");
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        Check(CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out string preferenceNonce),
            "the HUD must fetch the saved preference when no familiar is active");
        foreach (string frame in CollectionProtocol.CreateParts(preferenceNonce,
            new[] { new CollectionItem(-123, true, false, true) }))
            CollectionSync.Receive(frame);
        Check(CollectionSync.PreferenceKnown && CollectionSync.PreferredPrefab == -123 &&
            !CollectionSync.CanSummonPreferred(-123), "a preference is retained but cannot summon without authorization");
        CollectionSync.SetCredential(Credential);
        Offer(-123);
        Check(CollectionSync.CanSummonPreferred(-123) && !CollectionSync.CanSummonPreferred(-124),
            "HUD summoning requires the saved, server-advertised familiar");
        int framesBeforeCooldown = ClientNetwork.Frames.Count;
        CollectionSync.ReceiveCooldown(CollectionProtocol.CreateFamiliarCooldown(30_000));
        Check(CollectionSync.CooldownSeconds is >= 29 and <= 30 && !CollectionSync.CanSummonPreferred(-123),
            "a death notification disables HUD summoning and starts the countdown");
        CollectionSync.Summon(-123);
        Check(ClientNetwork.Frames.Count == framesBeforeCooldown,
            "summon requests are not sent while the shared cooldown is active");
        typeof(CollectionSync).GetField("_cooldownUntil", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() - 1);
        CollectionSync.Update();
        Check(CollectionSync.CooldownSeconds == 0 && CollectionSync.CanSummonPreferred(-123),
            "summoning becomes available when the countdown expires");
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Summon(-123);
        Check(CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out string summonNonce,
            out int? summoned, out _) && summoned == -123 && !CollectionSync.CanSummonPreferred(-123),
            "HUD summon uses the normal guarded command and prevents duplicates");
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(summonNonce, "REJECTED"));
        CollectionSync.SetCredential(null);
        typeof(CollectionSync).GetField("_lastHudAttempt", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        typeof(CollectionSync).GetField("_hudStarted", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() - 4 * Stopwatch.Frequency);
        CollectionSync.Update();
        Check(HudProgressPanel.Status is null && !CollectionSync.IsPending, "a timed-out HUD must not retain stale status");
        typeof(CollectionSync).GetField("_lastHudAttempt", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Update();
        CollectionSync.Request();
        Check(CollectionSync.IsPending, "a panel read should be deferred rather than lost behind a HUD read");
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        CollectionSync.Update();
        Check(CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out _),
            "an explicit panel read must take priority over background HUD polling");
        CollectionSync.Reset();
        HudProgressPanel.IsVisible = false;
        Check(HudProgressPanel.Status is null && !CollectionSync.PreferenceKnown &&
            CollectionSync.PreferredPrefab is null, "reconnect must clear HUD status and preference");
    }

    private static void CheckHudInterruption()
    {
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        HudProgressPanel.IsVisible = true;
        CollectionSync.Enable();
        var status = new HudStatusView(new ProgressionView(3, 90, 50, 100, 0, 100, 0, 100),
            HudFamiliarState.Active, -123);
        var progress = new FamiliarProgressView(-123, 2, 20, 100);
        HudProgressPanel.SetSnapshot(status, progress);
        CollectionSync.Update();
        Check(CollectionSync.IsPending, "HUD refresh is in flight before interruption");
        CollectionSync.Request(true);
        Check(HudProgressPanel.Status == status && HudProgressPanel.Progress == progress,
            "interrupting a HUD refresh for a menu retains the last valid display");
        HudProgressPanel.IsVisible = false;
        CollectionSync.Reset();
    }

    private static void CheckCollectionActions()
    {
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Check(ClientNetwork.Frames.Count == 0, "enabling collection actions must not send a familiar command");
        CollectionSync.Select(-123);
        Check(CollectionProtocol.TryReadAction(ClientNetwork.Frames[^1], out string nonce, out CollectionAction action, out string credential) &&
            action.Kind == CollectionActionKind.Select && action.PrefabId == -123 && credential == Credential,
            "preference action must remain available");
        foreach (string part in CollectionProtocol.CreateParts(nonce, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        CollectionSync.Favorite(-123, true);
        Check(CollectionProtocol.TryReadAction(ClientNetwork.Frames[^1], out _, out action, out credential) &&
            action.Kind == CollectionActionKind.Favorite && action.PrefabId == -123 && action.Favorite && credential == Credential,
            "favorite action must remain available");
        CollectionSync.Reset();
    }

    private static void CheckFamiliarCommands()
    {
        const string nonce = "0123456789ABCDEF";
        string summon = CollectionProtocol.CreateSummon(nonce, -123, Credential);
        Check(CollectionProtocol.TryReadFamiliarCommand(summon, out string parsedNonce, out int? id, out string credential) &&
            parsedNonce == nonce && id == -123 && credential == Credential, "summon frame round trip");
        string dismiss = CollectionProtocol.CreateDismiss(nonce, Credential);
        Check(CollectionProtocol.TryReadFamiliarCommand(dismiss, out parsedNonce, out id, out credential) &&
            parsedNonce == nonce && id is null && credential == Credential, "dismiss frame round trip");
        Check(!CollectionProtocol.TryReadFamiliarCommand(summon.Replace("-123", "0"), out _, out _, out _) &&
            !CollectionProtocol.TryReadFamiliarCommand(summon.Replace("-123", "+123"), out _, out _, out _) &&
            !CollectionProtocol.TryReadFamiliarCommand(dismiss + "|extra", out _, out _, out _) &&
            !CollectionProtocol.TryReadFamiliarCommand(dismiss.Replace(Credential, "bad"), out _, out _, out _),
            "malformed familiar commands must be rejected");

        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Offer(-123);
        CollectionSync.Summon(-123);
        Check(!CollectionSync.CanSummonPreferred(-123), "a pending summon cannot be repeated");
        Check(CollectionSync.IsPending && CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1],
            out parsedNonce, out id, out _) && id == -123, "summon should send and wait");
        foreach (string part in CollectionProtocol.CreateParts(parsedNonce, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        Check(CollectionSync.IsPending, "collection snapshot cannot acknowledge a summon");
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(nonce, "UNAVAILABLE"));
        Check(CollectionSync.IsPending, "wrong nonce must not complete a command");
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(parsedNonce, "UNAVAILABLE"));
        Check(!CollectionSync.IsPending && FamiliarCollectionPanel.Error!.Contains("UNAVAILABLE"),
            "unavailable backend must be explicit");
        Offer();
        CollectionSync.Dismiss();
        Check(CollectionSync.IsPending && CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1],
            out _, out id, out _) && id is null, "dismiss should send");
        SetStartedInPast(typeof(CollectionSync));
        CollectionSync.Update();
        Check(FamiliarCollectionPanel.Error!.Contains("UNKNOWN") &&
            FamiliarCollectionPanel.FamiliarWarning!.Contains("UNKNOWN"), "timeout must warn about uncertain familiar state");
        CollectionSync.Request(true);
        Check(CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out parsedNonce), "refresh should send");
        foreach (string part in CollectionProtocol.CreateParts(parsedNonce, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        Check(FamiliarCollectionPanel.FamiliarWarning!.Contains("UNKNOWN"),
            "collection refresh cannot resolve active familiar uncertainty");
        CollectionSync.Reset();

        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        FutureTimestamp(typeof(CollectionSync), "_lastSnapshot");
        Offer();
        CollectionSync.Dismiss();
        CollectionSync.SetCredential(null);
        CollectionSync.Update();
        Check(!CollectionSync.IsPending && ClientNetwork.Frames.Count == 0 &&
            FamiliarCollectionPanel.Error!.Contains("CANCELED"), "revocation must cancel a deferred dismiss");
        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Offer();
        CollectionSync.Dismiss();
        CollectionSync.SetCredential(Replacement);
        Check(!CollectionSync.IsPending && FamiliarCollectionPanel.Error!.Contains("UNKNOWN"),
            "revocation of a sent dismiss must report unknown outcome");
        CollectionSync.Reset();
    }

    private static void Offer(params int[] prefabs)
    {
        CollectionSync.Availability.Begin("0000000000000000", 0);
        CollectionSync.Availability.Accept("0000000000000000", prefabs);
    }

    private static void CheckCredentialLifecycle(Type type, string timestamp, Action reset, Action enable,
        Action<string?> credential, Action action, Action request, Action update, Func<bool> pending,
        Func<bool> canRequest, Func<string?> error, Func<int> availabilityRefreshes)
    {
        reset();
        enable();
        credential(Credential);
        ClientNetwork.Frames.Clear();
        FutureTimestamp(type, timestamp);
        action();
        Check(pending(), $"{type.Name}: action should be deferred");
        credential(null);
        Check(!pending() && error()!.Contains("CANCELED"), $"{type.Name}: unsent action must be canceled");
        update();
        Check(ClientNetwork.Frames.Count == 0, $"{type.Name}: revoked action must not send");

        reset();
        enable();
        credential(Credential);
        action();
        Check(pending() && ClientNetwork.Frames.Count == 1, $"{type.Name}: action should send");
        credential(null);
        Check(!pending() && error()!.Contains("UNKNOWN"), $"{type.Name}: sent action must be unknown");
        int refreshes = availabilityRefreshes();
        credential(Replacement);
        Check(canRequest() && availabilityRefreshes() > refreshes,
            $"{type.Name}: restored verification must update refresh availability");
        enable();
        Check(error()!.Contains("UNKNOWN"), $"{type.Name}: availability must not hide unknown outcome");
        reset();
        Check(!pending(), $"{type.Name}: reset must clear pending state");

        ClientNetwork.Frames.Clear();
        enable();
        credential(Credential);
        action();
        SetStartedInPast(type);
        update();
        Check(!pending() && error()!.Contains("UNKNOWN"), $"{type.Name}: timed out action must be unknown");
        enable();
        Check(error()!.Contains("UNKNOWN"), $"{type.Name}: timeout outcome must survive availability update");
        type.GetField(timestamp, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, 0L);
        request();
        Check(pending(), $"{type.Name}: refresh should send after timeout");
        SetStartedInPast(type);
        update();
        Check(error()!.Contains("UNKNOWN"), $"{type.Name}: failed refresh must preserve unknown outcome");
        reset();
    }

    private static void FutureTimestamp(Type type, string name) =>
        type.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() + Stopwatch.Frequency);

    private static void SetStartedInPast(Type type) =>
        type.GetField("_started", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() - 16 * Stopwatch.Frequency);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
