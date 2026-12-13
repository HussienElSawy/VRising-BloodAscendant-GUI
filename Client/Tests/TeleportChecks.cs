using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class TeleportChecks
{
    private const string Key = "0123456789ABCDEF0123456789ABCDEF";
    private const string Nonce = "0123456789ABCDEF";
    internal static void Run()
    {
        var item = new TeleportItem(Guid.NewGuid().ToString("N"), "Castle East", true);
        foreach (TeleportAction action in new[]
        {
            new TeleportAction(TeleportActionKind.View), new(TeleportActionKind.Save, Name: "Castle East"),
            new(TeleportActionKind.Visibility, item.Id, Visible: true), new(TeleportActionKind.Delete, item.Id),
            new(TeleportActionKind.Travel, item.Id)
        })
        {
            string frame = TeleportProtocol.CreateRequest(Nonce, Key, action);
            Check(frame.Length < 240 && TeleportProtocol.TryReadRequest(frame, out string nonce, out string key, out var parsed) &&
                nonce == Nonce && key == Key && parsed == action, "all location-only action envelopes roundtrip");
            Check(!TeleportProtocol.TryReadRequest(frame + "|1,2,3", out _, out _, out _),
                "client-supplied coordinates and additional payloads are rejected");
        }
        Check(!TeleportProtocol.ValidName("<b>Home</b>") && !TeleportProtocol.ValidName("Home\nOther") &&
            !TeleportProtocol.ValidName(" Home") && !TeleportProtocol.ValidName(new string('x', 33)),
            "names are bounded and cannot inject chat or markup");
        var snapshot = new TeleportSnapshot(0, 10, new[] { item });
        var frames = TeleportProtocol.CreateParts(Nonce, snapshot);
        var assembler = new TeleportAssembler(Nonce);
        Check(!assembler.TryAdd(frames[1], out _) && assembler.TryAdd(frames[0], out var assembled) &&
            assembled!.Items.Single() == item && assembled.Limit == 0,
            "out-of-order snapshots assemble atomically and retain places after a server limit reduction");
        assembler = new(Nonce);
        assembler.TryAdd(frames[0], out _);
        Throws(() => assembler.TryAdd(TeleportProtocol.CreateParts(Nonce, snapshot with { Limit = 2 })[1], out _),
            "mixed response headers must fail");
        var publicItem = new TeleportItem(Guid.NewGuid().ToString("N"), item.Name, true, true);
        var combined = new TeleportSnapshot(0, 0, new[] { publicItem, item });
        assembler = new(Nonce);
        TeleportSnapshot? combinedResult = null;
        foreach (string part in TeleportProtocol.CreateParts(Nonce, combined)) assembler.TryAdd(part, out combinedResult);
        Check(combinedResult!.Items[0].IsPublic && !combinedResult.Items[1].IsPublic &&
            combinedResult.Items.Count(place => !place.IsPublic) == 1,
            "public provenance survives the wire and names are unique within, not across, destination families");
        Check(!TeleportProtocol.TryReadPart(TeleportProtocol.CreateParts(Nonce, combined)[1].Replace(":P", ":ADMIN"), out _),
            "unknown public provenance markers are rejected");
        var maximum = new TeleportSnapshot(100, 0, Enumerable.Range(0, 200)
            .Select(i => new TeleportItem(Guid.NewGuid().ToString("N"), "Place " + i, true, i < 100)).ToArray());
        assembler = new(Nonce);
        TeleportSnapshot? maximumResult = null;
        foreach (string part in TeleportProtocol.CreateParts(Nonce, maximum).Reverse())
            assembler.TryAdd(part, out maximumResult);
        Check(maximumResult?.Items.Count == 200 &&
            !TeleportProtocol.ValidSnapshot(maximum with
            { Items = maximum.Items.Select(place => place with { IsPublic = true }).ToArray() }),
            "a full personal and public catalogue assembles within independent bounded capacities");

        float screenshotX = 0, screenshotY = 0, screenshotHeight = 0;
        Check(TeleportHudLayout.TryClockBounds((417, 497), (491, 497), (417, 571),
            out float clockLeft, out float clockBottom, out float clockTop) &&
            TeleportHudLayout.TryPlace(742, 575, 1, clockLeft, clockBottom, clockTop, 2,
                out screenshotX, out screenshotY, out screenshotHeight) &&
            Math.Abs(742 + screenshotX - 323) < 0.001f &&
            Math.Abs(575 + screenshotY - screenshotHeight * TeleportHudLayout.CompactScale / 2 - 497) < 0.001f,
            "reported screenshot aligns the panel with the visible clock center and leaves a 20-pixel gap, not the oversized root gap");
        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            float cosine = (float)Math.Cos(degrees * Math.PI / 180);
            float sine = (float)Math.Sin(degrees * Math.PI / 180);
            Check(TeleportHudLayout.TryClockBounds((417, 497),
                (417 + 74 * cosine, 497 + 74 * sine), (417 - 74 * sine, 497 + 74 * cosine),
                out float rotatedLeft, out float rotatedBottom, out float rotatedTop) &&
                Math.Abs(rotatedLeft - 343) < 0.001f &&
                Math.Abs(rotatedBottom - 423) < 0.001f && Math.Abs(rotatedTop - 571) < 0.001f,
                "visible circular clock bounds do not inflate or move as its artwork rotates");
        }
        Check(TeleportHudLayout.TryClockBounds((834, 994), (982, 994), (834, 1142),
            out float scaledLeft, out float scaledBottom, out float scaledTop) &&
            TeleportHudLayout.TryPlace(1484, 1150, 2, scaledLeft, scaledBottom, scaledTop, 2,
                out float scaledX, out float scaledY, out float scaledHeight) &&
            Math.Abs(scaledX - screenshotX) < 0.001f && Math.Abs(scaledY - screenshotY) < 0.001f &&
            Math.Abs(scaledHeight - screenshotHeight) < 0.001f &&
            TeleportHudLayout.TryClockBounds((417, 497), (343, 497), (417, 571),
                out float mirroredLeft, out _, out _) && Math.Abs(mirroredLeft - 343) < 0.001f,
            "visible clock placement preserves its gap across canvas scales and mirrored artwork");
        Check(!TeleportHudLayout.TryClockBounds((0, 0), (0, 0), (0, 0), out _, out _, out _) &&
            !TeleportHudLayout.TryClockBounds((0, 0), (10, 10), (20, 20), out _, out _, out _) &&
            !TeleportHudLayout.TryClockBounds((float.NaN, 497), (491, 497), (417, 571), out _, out _, out _) &&
            !TeleportHudLayout.TryClockBounds((417, 497), (float.PositiveInfinity, 497), (417, 571), out _, out _, out _),
            "missing or invalid clock artwork cannot produce a misleading placement");
        Check(TeleportHudLayout.TryPlace(742, 575, 1, 333, 413, 581, 2,
            out _, out float clippedY, out float clippedHeight) &&
            Math.Abs(575 + clippedY - clippedHeight * TeleportHudLayout.CompactScale / 2 - 497) < 0.001f &&
            !TeleportHudLayout.TryPlace(742, 575, 1, 333, 580, 590, 2, out _, out _, out _),
            "a clock slightly clipped by the screen's top edge retains visible-center alignment; an off-screen clock is rejected");

        Check(TeleportHudLayout.TryPlace(1920, 1080, 1, 1640, 900, 1060, 3, out float x, out float y, out float height) &&
            Math.Abs(1920 + x + TeleportHudLayout.ClockGap - 1640) < 0.001f &&
            Math.Abs(1080 + y - height * TeleportHudLayout.CompactScale / 2 - 980) < 0.001f &&
            height - TeleportHudLayout.Padding * 2 - TeleportHudLayout.HeaderHeight - TeleportHudLayout.FooterHeight ==
                TeleportHudLayout.ContentHeight(3),
            "compact panel sits left of and vertically aligned with the clock, retaining its complete styled layout");
        Check(TeleportHudLayout.TryPlace(694, 381, 1, 300, 210, 360, 2, out float compactX, out float compactY, out float compactHeight) &&
            Math.Abs(694 + compactX - 280) < 0.001f &&
            Math.Abs(TeleportHudLayout.Width * TeleportHudLayout.CompactScale - 147.2f) < 0.001f &&
            Math.Abs(compactHeight * TeleportHudLayout.CompactScale - 113.6f) < 0.001f &&
            381 + compactY <= 360 && 381 + compactY - compactHeight * TeleportHudLayout.CompactScale >= 210,
            "the supplied screenshot's two shortcuts fit in a smaller panel beside, not below, the clock");
        Check(TeleportHudLayout.TryPlace(3840, 2160, 2, 3280, 1800, 2120, 3, out float sx, out float sy, out float sh) &&
            Math.Abs(sx - x) < 0.001f && Math.Abs(sy - y) < 0.001f && Math.Abs(sh - height) < 0.001f &&
            TeleportHudLayout.TryPlace(1920, 1080, 1, 1640, 900, 1060, 200, out _, out float longY, out float longHeight) &&
            longHeight == TeleportHudLayout.MaximumHeight &&
            longHeight < TeleportHudLayout.ContentHeight(200) &&
            1080 + longY <= 1080 - TeleportHudLayout.Padding &&
            1080 + longY - longHeight * TeleportHudLayout.CompactScale >= TeleportHudLayout.Padding,
            "clock placement scales consistently and keeps long lists capped, scrollable and on screen");
        Check(!TeleportHudLayout.TryPlace(1920, 1080, 0, 1640, 900, 1060, 3, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(float.NaN, 1080, 1, 1640, 900, 1060, 3, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(694, 381, 1, 100, 210, 360, 2, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(694, 100, 1, 300, 20, 90, 2, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(694, 381, 1, 300, 210, 210, 2, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(694, 381, 1, 300, -1, 360, 2, out _, out _, out _) &&
            !TeleportHudLayout.TryPlace(694, 381, 1, 300, 210, float.PositiveInfinity, 2, out _, out _, out _),
            "invalid, collapsed, offscreen or crowded clock geometry cannot create an overlapping HUD");
        Check(TeleportHudLayout.StatusText(10, false, false, false) == "CD 00:10" &&
            TeleportHudLayout.StatusText(28, true, true, false) == "CD 00:28 / ERROR" &&
            TeleportHudLayout.StatusText(90, false, false, false) == "CD 01:30" &&
            TeleportHudLayout.StatusText(3600, false, false, false) == "CD 1:00:00" &&
            TeleportHudLayout.StatusText(0, false, false, true) == "READY" &&
            TeleportHudLayout.StatusText(0, true, false, false) == "PENDING" &&
            TeleportHudLayout.StatusText(0, false, true, true) == "ERROR - SETTINGS",
            "countdown stays readable during other requests/errors and distinguishes ready, pending and failed states");

        TeleportSync.Reset();
        ClientNetwork.Frames.Clear();
        TeleportSync.SetWorld(new Unity.Entities.World());
        TeleportSync.SetCredential(Key);
        Respond(snapshot);
        Check(TeleportSync.Snapshot?.Items.Single() == item && TeleportSync.Cooldown is > 0 and <= 10 && !TeleportSync.CanTravel,
            "verified initial snapshot restores HUD preferences and the authoritative ten-second cooldown");
        AllowNextSend();
        TeleportSync.Request(new(TeleportActionKind.Visibility, item.Id, Visible: false));
        Respond(snapshot with { Items = new[] { item with { Visible = false } } });
        Check(TeleportSync.Snapshot!.Items.Single().Visible == false && !TeleportSync.IsPending,
            "visibility changes publish only after an authoritative response");
        AllowNextSend();
        TeleportSync.Request(new(TeleportActionKind.Save, Name: "New Place"));
        string request = ClientNetwork.Frames.Last();
        TeleportProtocol.TryReadRequest(request, out string pendingNonce, out _, out _);
        TeleportSync.ReceiveError(TeleportProtocol.CreateError(Nonce, "LIMIT"));
        Check(TeleportSync.IsPending, "unrelated errors cannot cancel a request");
        TeleportSync.ReceiveError(TeleportProtocol.CreateError(pendingNonce, "LIMIT"));
        Check(!TeleportSync.IsPending && TeleportSync.HasError && TeleportSync.Snapshot.Items.Count == 1,
            "server limit errors preserve the confirmed list rather than hiding/rebuilding it");
        AllowNextSend();
        TeleportSync.Request(new(TeleportActionKind.Visibility, item.Id, Visible: true));
        int sent = ClientNetwork.Frames.Count;
        TeleportSync.Invalidate();
        TeleportSync.Update();
        Check(ClientNetwork.Frames.Count == sent, "catalogue invalidations never interrupt an outstanding mutation");
        Respond(snapshot);
        AllowNextSend();
        TeleportSync.Update();
        Check(ClientNetwork.Frames.Count == sent + 1 &&
            TeleportProtocol.TryReadRequest(ClientNetwork.Frames.Last(), out _, out _, out var refresh) &&
            refresh?.Kind == TeleportActionKind.View, "public changes queue a safe refresh after the mutation completes");
        Respond(combined);
        Check(TeleportSync.Snapshot!.Items.Any(place => place.IsPublic),
            "the refreshed public catalogue is published atomically");
        TeleportSync.SetCredential(null);
        Check(TeleportSync.Snapshot is null && !TeleportSync.CanRequest, "revocation removes previous connection destinations");
        TeleportSync.Reset();
        Console.WriteLine("Teleport protocol, HUD layout and client synchronization checks passed.");
    }

    private static void AllowNextSend() => typeof(TeleportSync)
        .GetField("_lastSent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
        .SetValue(null, Environment.TickCount64 - 1000);

    private static void Respond(TeleportSnapshot snapshot)
    {
        Check(TeleportProtocol.TryReadRequest(ClientNetwork.Frames.Last(), out string nonce, out _, out _),
            "client sent a well-formed authenticated request");
        foreach (string part in TeleportProtocol.CreateParts(nonce, snapshot)) TeleportSync.Receive(part);
    }
    private static void Throws(Action action, string message)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new Exception("Teleport: " + message);
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception("Teleport: " + message); }
}
