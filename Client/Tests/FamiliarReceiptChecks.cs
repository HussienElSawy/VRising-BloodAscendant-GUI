using System.Diagnostics;
using System.Reflection;
using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class FamiliarReceiptChecks
{
    private const string Credential = "0123456789ABCDEF0123456789ABCDEF";
    private const int Prefab = -1905691330;

    internal static void Run()
    {
        Framing();
        Matching();
        SyncFlow();
        Availability();
        AvailabilityFlow();
        Console.WriteLine("Client familiar receipt checks passed.");
    }

    private static void Framing()
    {
        const string nonce = "0011223344556677";
        int[] catalog = Enumerable.Range(1, 80).Select(index => int.MinValue + index).ToArray();
        string offers = CollectionProtocol.CreateFamiliarAvailability(nonce, catalog);
        Check(offers.Length <= 500 && CollectionProtocol.TryReadFamiliarAvailability(offers, out string offerNonce,
            out int[] decoded) && offerNonce == nonce && decoded.SequenceEqual(catalog),
            "eighty captured V Blood offers round trip within the native chat limit");
        string header = $"{CollectionProtocol.Prefix}|W|{nonce}|";
        foreach (string invalid in new[] { "", "AAAAAA==", "AQAAAAEAAAA=", "AQ==", "!!!", offers[(offers.LastIndexOf('|') + 1)..] + " " })
            Check(!CollectionProtocol.TryReadFamiliarAvailability(header + invalid, out _, out _),
                "invalid compact familiar offers are refused");
        bool offersThrew = false;
        try { CollectionProtocol.CreateFamiliarAvailability(nonce, Enumerable.Range(1, 81).ToArray()); }
        catch (ArgumentException) { offersThrew = true; }
        Check(offersThrew, "offers above the native chat capacity are refused");
        string summon = CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab);
        string dismiss = CollectionProtocol.CreateFamiliarReceipt(nonce, null);
        Check(CollectionProtocol.TryReadFamiliarReceipt(summon, out string read, out int? id) && read == nonce && id == Prefab,
            "summon receipt round trip");
        Check(CollectionProtocol.TryReadFamiliarReceipt(dismiss, out _, out id) && id is null && dismiss.EndsWith("|0"),
            "dismiss receipt uses 0 for no familiar");
        bool threw = false;
        try { CollectionProtocol.CreateFamiliarReceipt(nonce, 0); } catch (ArgumentOutOfRangeException) { threw = true; }
        Check(threw, "literal 0 prefab must not be encodable");
        string prefix = CollectionProtocol.Prefix;
        foreach (string malformed in new[]
        {
            summon + "|extra", $"{prefix}|L|{nonce}", $"{prefix}|L||{Prefab}", $"{prefix}|C|{nonce}|{Prefab}",
            $"{prefix}|L|{nonce}|+123", $"{prefix}|L|{nonce}|0123", $"{prefix}|L|{nonce}|-0", $"{prefix}|L|{nonce}| 1",
            $"{prefix}|L|{nonce}|abc", $"[BloodAscendantSigil:1]|L|{nonce}|{Prefab}", summon.Replace(nonce, "not a nonce")
        })
            Check(!CollectionProtocol.TryReadFamiliarReceipt(malformed, out _, out _), $"malformed receipt accepted: {malformed}");
    }

    private static void Matching()
    {
        Check(FamiliarReceipts.Matches("A", false, Prefab, "A", Prefab), "matching summon receipt");
        Check(FamiliarReceipts.Matches("A", true, null, "A", null), "matching dismiss receipt");
        Check(!FamiliarReceipts.Matches(null, false, Prefab, "A", Prefab) &&
            !FamiliarReceipts.Matches("A", false, Prefab, "B", Prefab) &&
            !FamiliarReceipts.Matches("A", false, Prefab, "a", Prefab), "nonce must match exactly");
        Check(!FamiliarReceipts.Matches("A", false, Prefab, "A", 123) &&
            !FamiliarReceipts.Matches("A", false, Prefab, "A", null) &&
            !FamiliarReceipts.Matches("A", true, null, "A", Prefab) &&
            !FamiliarReceipts.Matches("A", false, null, "A", null), "receipt must match the requested outcome");
    }

    private static void SyncFlow()
    {
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt("0011223344556677", Prefab));
        Check(ClientNetwork.Frames.Count == 0 && !CollectionSync.IsPending, "unsolicited receipts are ignored");

        Advertise(Prefab);
        int baseline = ClientNetwork.Frames.Count;
        CollectionSync.Summon(Prefab);
        Check(CollectionSync.IsPending && CollectionSync.Availability.CanSummon(
            new FamiliarCollectionEntry(Prefab, "Alpha Wolf", true, false, false)) &&
            CollectionSync.Availability.CanDismiss, "summoning keeps controls visible but pending");
        Check(CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out string nonce, out _, out _),
            "summon should send");
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt("FFEEDDCCBBAA9988", Prefab));
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, null));
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab + 1));
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab) + "|x");
        foreach (string part in CollectionProtocol.CreateParts(nonce, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        Check(CollectionSync.IsPending && ClientNetwork.Frames.Count == baseline + 1,
            "wrong nonce, outcome, malformed receipt or snapshot must not complete a summon");
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab));
        string refresh = "";
        Check(FamiliarCollectionPanel.FamiliarWarning == FamiliarReceipts.SummonAcknowledged &&
            FamiliarCollectionPanel.FamiliarWarning.Contains("AT RECEIPT") &&
            ClientNetwork.Frames.Count == baseline + 2 && CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out refresh),
            "matching receipt acknowledges at receipt and refreshes the collection");
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab));
        Check(ClientNetwork.Frames.Count == baseline + 2, "duplicate receipt is ignored");
        foreach (string part in CollectionProtocol.CreateParts(refresh, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        Check(!CollectionSync.IsPending, "refresh completes");

        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Advertise();
        CollectionSync.Dismiss();
        Check(CollectionSync.IsPending && CollectionSync.Availability.CanDismiss,
            "dismissing keeps controls visible but pending");
        CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out nonce, out _, out _);
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab));
        Check(CollectionSync.IsPending, "a summon receipt cannot acknowledge a dismissal");
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, null));
        Check(FamiliarCollectionPanel.FamiliarWarning == FamiliarReceipts.DismissAcknowledged, "dismissal acknowledged");

        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Advertise(Prefab);
        CollectionSync.Summon(Prefab);
        CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out nonce, out _, out _);
        typeof(CollectionSync).GetField("_started", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, Stopwatch.GetTimestamp() - 20 * Stopwatch.Frequency);
        CollectionSync.Update();
        int frames = ClientNetwork.Frames.Count;
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab));
        Check(FamiliarCollectionPanel.FamiliarWarning!.Contains("UNKNOWN") && FamiliarCollectionPanel.Error!.Contains("UNKNOWN") &&
            ClientNetwork.Frames.Count == frames, "a receipt after timeout cannot resolve an unknown outcome");

        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);
        Advertise(Prefab);
        CollectionSync.Summon(Prefab);
        CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out nonce, out _, out _);
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(nonce, "FAILED"));
        CollectionSync.ReceiveFamiliarReceipt(CollectionProtocol.CreateFamiliarReceipt(nonce, Prefab));
        Check(FamiliarCollectionPanel.FamiliarWarning!.Contains("UNKNOWN") && !CollectionSync.IsPending,
            "FAILED remains unknown and cannot be overridden by a later receipt");
        CollectionSync.Reset();
    }

    private static void Availability()
    {
        var wolf = new FamiliarCollectionEntry(Prefab, "Alpha Wolf", true, false, false);
        var uncaptured = wolf with { Captured = false };
        var other = new FamiliarCollectionEntry(123, "Other", true, false, false);
        var state = new FamiliarAvailability(10);
        Check(!state.CanSummon(wolf) && !state.CanDismiss && !state.Accept("A", new[] { Prefab }),
            "no controls or unsolicited advertisement before a query");
        state.Begin("A", 0);
        Check(state.IsQuerying && !state.Accept("B", new[] { Prefab }) && !state.Accept("A", new[] { 0 }) &&
            !state.CanDismiss, "wrong nonce or invalid IDs are ignored");
        Check(state.Accept("A", new[] { Prefab }) && state.CanSummon(wolf) && state.CanDismiss &&
            !state.CanSummon(uncaptured) && !state.CanSummon(other), "only advertised captured prefabs can be summoned");
        Check(!state.Accept("A", new[] { Prefab, 123 }) && !state.CanSummon(other), "an advertisement cannot be replayed");
        state.Begin("C", 100);
        Check(state.IsQuerying && state.CanSummon(wolf) && state.CanDismiss,
            "re-querying keeps the last authorized controls visible while pending");
        Check(!state.Expire(109) && state.Expire(110) && !state.IsQuerying && !state.CanDismiss,
            "an unanswered query hides controls");
        state.Begin("D", 0);
        Check(state.Accept("D", Array.Empty<int>()) && state.Advertised && state.CanDismiss && !state.CanSummon(wolf),
            "an empty advertisement allows dismiss but no summon");
        state.Begin("E", 0);
        Check(!state.Reject("X") && state.Reject("E") && !state.Advertised, "a matching error hides controls");
        state.Begin("F", 0);
        state.Accept("F", new[] { Prefab });
        state.Invalidate();
        Check(!state.CanSummon(wolf) && !state.CanDismiss, "invalidation hides controls");
    }

    private static readonly FieldInfo LastSnapshot =
        typeof(CollectionSync).GetField("_lastSnapshot", BindingFlags.NonPublic | BindingFlags.Static)!;

    private static void Age() => LastSnapshot.SetValue(null, Stopwatch.GetTimestamp() - Stopwatch.Frequency);

    // Completes a snapshot, then returns the availability query the client sends afterwards (or null).
    private static string? SnapshotThenQuery()
    {
        Age();
        CollectionSync.Request(true);
        CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out string request);
        foreach (string part in CollectionProtocol.CreateParts(request, Array.Empty<CollectionItem>()))
            CollectionSync.Receive(part);
        Age();
        int before = ClientNetwork.Frames.Count;
        CollectionSync.Update();
        if (ClientNetwork.Frames.Count == before ||
            !CollectionProtocol.TryReadFamiliarAvailabilityRequest(ClientNetwork.Frames[^1], out string nonce, out string credential))
            return null;
        Check(credential == Credential, "availability query carries the action credential");
        return nonce;
    }

    private static void Advertise(params int[] prefabs)
    {
        string nonce = SnapshotThenQuery() ?? throw new InvalidOperationException("Availability was not queried.");
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce, prefabs));
        Check(CollectionSync.Availability.Advertised && !CollectionSync.IsPending, "advertisement accepted");
        Age();
    }

    private static void AvailabilityFlow()
    {
        var wolf = new FamiliarCollectionEntry(Prefab, "Alpha Wolf", true, false, false);
        CollectionSync.Reset();
        ClientNetwork.Frames.Clear();
        CollectionSync.Enable();
        Age();
        CollectionSync.Request(true);
        CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out string read);
        foreach (string part in CollectionProtocol.CreateParts(read, Array.Empty<CollectionItem>())) CollectionSync.Receive(part);
        Age();
        CollectionSync.Update();
        CollectionSync.Summon(Prefab);
        CollectionSync.Dismiss();
        Check(ClientNetwork.Frames.Count == 1, "without action credentials there is no query, summon or dismiss");

        CollectionSync.SetCredential(Credential);
        Age();
        CollectionSync.Update();
        Check(CollectionProtocol.TryReadFamiliarAvailabilityRequest(ClientNetwork.Frames[^1], out string credentialNonce, out _),
            "credentials arriving after the first snapshot must trigger availability");
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(credentialNonce, "BUSY"));
        Age();
        CollectionSync.Update();
        Check(CollectionProtocol.TryReadFamiliarAvailabilityRequest(ClientNetwork.Frames[^1], out string retryNonce, out _) &&
            retryNonce != credentialNonce, "a transient busy reply must retry availability with a fresh nonce");
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(retryNonce, new[] { Prefab }));
        Check(CollectionSync.Availability.CanSummon(wolf), "retry must expose supported captured familiars");
        CollectionSync.SetCredential(null);
        CollectionSync.SetCredential(Credential);
        int frames = ClientNetwork.Frames.Count;
        CollectionSync.Summon(Prefab);
        CollectionSync.Dismiss();
        Check(ClientNetwork.Frames.Count == frames, "a server that has not advertised gets no familiar command");

        string? nonce = SnapshotThenQuery();
        Check(nonce != null && CollectionSync.IsPending && !CollectionSync.Availability.CanDismiss,
            "a snapshot with credentials queries availability and blocks other requests until answered");
        string? error = FamiliarCollectionPanel.Error;
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability("FFEEDDCCBBAA9988", new[] { Prefab }));
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce!, new[] { Prefab }) + "|x");
        Check(!CollectionSync.Availability.Advertised, "wrong-nonce or malformed advertisements are ignored");
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(nonce!, "UNAVAILABLE"));
        Check(!CollectionSync.IsPending && !CollectionSync.Availability.Advertised && FamiliarCollectionPanel.Error == error,
            "a refused query silently hides controls");

        nonce = SnapshotThenQuery();
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce!, new[] { 123 }));
        frames = ClientNetwork.Frames.Count;
        CollectionSync.Summon(Prefab);
        Check(!CollectionSync.Availability.CanSummon(wolf) && ClientNetwork.Frames.Count == frames,
            "a prefab the server did not advertise cannot be summoned");

        Advertise(Prefab);
        frames = ClientNetwork.Frames.Count;
        CollectionSync.Summon(Prefab);
        CollectionSync.Summon(Prefab);
        Check(ClientNetwork.Frames.Count == frames + 1 &&
            CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out _, out _, out _) &&
            CollectionSync.IsPending && CollectionSync.Availability.Advertised,
            "an advertised summon sends exactly once and retains visible controls while pending");
        CollectionProtocol.TryReadFamiliarCommand(ClientNetwork.Frames[^1], out string commandNonce, out _, out _);
        CollectionSync.ReceiveError(CollectionProtocol.CreateError(commandNonce, "UNAVAILABLE"));
        Check(!CollectionSync.Availability.Advertised && !CollectionSync.IsPending,
            "a server command refusal invalidates the retained advertisement");
        CollectionSync.Reset();
        CollectionSync.Enable();
        CollectionSync.SetCredential(Credential);

        nonce = SnapshotThenQuery();
        error = FamiliarCollectionPanel.Error;
        typeof(FamiliarAvailability).GetField("_started", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(CollectionSync.Availability, Stopwatch.GetTimestamp() - 10 * Stopwatch.Frequency);
        CollectionSync.Update();
        Check(!CollectionSync.IsPending && !CollectionSync.Availability.Advertised && FamiliarCollectionPanel.Error == error,
            "an unanswered query (older server) silently times out");
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce!, new[] { Prefab }));
        Check(!CollectionSync.Availability.Advertised, "a late advertisement is ignored");
        frames = ClientNetwork.Frames.Count;
        Age();
        CollectionSync.Request();
        CollectionProtocol.TryReadRequest(ClientNetwork.Frames[^1], out read);
        foreach (string part in CollectionProtocol.CreateParts(read, Array.Empty<CollectionItem>())) CollectionSync.Receive(part);
        Age();
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == frames + 1, "automatic refreshes do not re-query a silent server");
        nonce = SnapshotThenQuery();
        Check(nonce != null, "an explicit refresh retries the query");
        CollectionSync.ReceiveFamiliarAvailability(CollectionProtocol.CreateFamiliarAvailability(nonce!, new[] { Prefab }));
        Check(CollectionSync.Availability.CanSummon(wolf), "the retried query can advertise");
        CollectionSync.SetCredential("FEDCBA9876543210FEDCBA9876543210");
        Check(!CollectionSync.Availability.Advertised, "a credential change clears the advertisement");
        CollectionSync.SetCredential(Credential);
        Advertise(Prefab);
        CollectionSync.Reset();
        Check(!CollectionSync.Availability.Advertised, "disconnect clears the advertisement");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}