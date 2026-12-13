using BloodAscendant.Client.UI;
using BloodAscendant.Shared;
using System.Diagnostics;
using System.Reflection;

internal static class ProgressRefreshChecks
{
    internal static void Run()
    {
        var refresh = new PeriodicRefresh(5000, 3);
        Check(!refresh.Due(true, true, 100000), "nothing is refreshed before the panel's first read");
        refresh.Attempted(1000);
        refresh.Succeeded();
        Check(!refresh.Due(true, true, 5999), "an open panel should not read before the interval");
        Check(refresh.Due(true, true, 6000), "an open panel should re-read saved progress after the interval");
        Check(!refresh.Due(false, true, 6000), "a hidden panel should not poll");
        Check(!refresh.Due(true, false, 6000), "an outstanding request should not be duplicated");
        refresh.Attempted(6000);
        refresh.Attempted(11000);
        refresh.Attempted(16000);
        Check(refresh.Paused && !refresh.Due(true, true, 100000), "repeated unanswered reads should stop polling");
        refresh.Resume();
        Check(refresh.Due(true, true, 21000), "opening or refreshing the panel should resume polling");
        refresh.Reset();
        Check(!refresh.Due(true, true, 100000), "a new connection should wait for its first read");

        ClientNetwork.Frames.Clear();
        CollectionSync.Reset();
        CollectionSync.Enable();
        ProgressionPanel.IsVisible = true;
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == 0, "polling should not replace the panel's explicit open request");
        Field("_lastSnapshot", Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == 1 &&
            CharacterStatsProtocol.TryReadRequest(ClientNetwork.Frames[0], out _),
            "a visible Character tab requests live stats after its initial snapshot");
        CharacterStatsProtocol.TryReadRequest(ClientNetwork.Frames[0], out string nonce);
        var stats = new CharacterStatsView(Enumerable.Range(0, CharacterStatsProtocol.StatCount).Select(i => i / 10f).ToArray());
        string reply = CharacterStatsProtocol.CreateResponse(nonce, stats);
        Check(reply.Length <= CharacterStatsProtocol.MaximumResponseLength && CharacterStatsProtocol.TryReadResponse(reply, out string parsed, out var decoded) &&
            parsed == nonce && decoded!.Values.SequenceEqual(stats.Values), "live stat values round-trip without losing precision");
        CollectionSync.ReceiveCharacterStats(CharacterStatsProtocol.CreateResponse("AAAAAAAAAAAAAAAA", stats));
        Check(ProgressionPanel.CharacterStats is null, "stale stat responses cannot populate a new request");
        CollectionSync.ReceiveCharacterStats(reply);
        Check(ProgressionPanel.CharacterStats == stats || ProgressionPanel.CharacterStats!.Values.SequenceEqual(stats.Values),
            "a matching effective stat snapshot populates the Character page");
        Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        CollectionSync.Update();
        CharacterStatsProtocol.TryReadRequest(ClientNetwork.Frames[^1], out nonce);
        float?[] changed = stats.Values.ToArray();
        changed[(int)CharacterStat.PhysicalPower] = 87.5f;
        CollectionSync.ReceiveCharacterStats(CharacterStatsProtocol.CreateResponse(nonce, new(changed)));
        Check(ProgressionPanel.CharacterStats![CharacterStat.PhysicalPower] == 87.5f,
            "a later equipment/board stat snapshot replaces the prior values without accumulating bonuses");
        Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        CollectionSync.Update();
        CharacterStatsProtocol.TryReadRequest(ClientNetwork.Frames[^1], out nonce);
        CollectionSync.ReceiveCharacterStats(CharacterStatsProtocol.ResponsePrefix + nonce + "|invalid");
        Check(ProgressionPanel.CharacterStats is null && !CollectionSync.IsPending,
            "a malformed correlated stat response is rejected immediately and clears stale values");
        Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        CollectionSync.Update();
        CharacterStatsProtocol.TryReadRequest(ClientNetwork.Frames[^1], out nonce);
        CollectionSync.ReceiveCharacterStats(CharacterStatsProtocol.CreateResponse(nonce, new(changed)));
        ProgressionPanel.IsVisible = false;
        int frames = ClientNetwork.Frames.Count;
        Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == frames, "hidden Character pages do not poll live stats");
        ProgressionPanel.IsVisible = true;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
            CollectionSync.Update();
            Field("_statsStarted", Stopwatch.GetTimestamp() - 4 * Stopwatch.Frequency);
            CollectionSync.Update();
        }
        frames = ClientNetwork.Frames.Count;
        Field("_lastStatsAttempt", Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency);
        CollectionSync.Update();
        Check(ClientNetwork.Frames.Count == frames && ProgressionPanel.CharacterStats is null,
            "three unanswered native stat requests stop polling and show unavailable instead of stale values");
        ProgressionPanel.IsVisible = false;
        CollectionSync.Reset();
        Check(ProgressionPanel.CharacterStats is null, "disconnect clears live character stats");
        CheckStatPayloads(stats);
        Console.WriteLine("Client progression refresh checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Field(string name, long value) => typeof(CollectionSync)
        .GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, value);

    private static void CheckStatPayloads(CharacterStatsView stats)
    {
        const string nonce = "ABCD1234ABCD1234";
        float?[] values = stats.Values.ToArray();
        values[(int)CharacterStat.MovementSpeed] = -1.25f;
        values[(int)CharacterStat.HealthRegen] = null;
        string reply = CharacterStatsProtocol.CreateResponse(nonce, new(values));
        Check(CharacterStatsProtocol.TryReadResponse(reply, out _, out var decoded) &&
            decoded![CharacterStat.MovementSpeed] == -1.25f && decoded[CharacterStat.HealthRegen] is null,
            "debuffs and explicitly unavailable optional native components round-trip without fabricated zeros");
        byte[] bytes = Convert.FromBase64String(reply.Substring(reply.LastIndexOf('|') + 1));
        foreach (float invalid in new[] { float.PositiveInfinity, float.NegativeInfinity, float.MinValue })
        {
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(bytes, invalid);
            Check(!CharacterStatsProtocol.TryReadResponse(CharacterStatsProtocol.ResponsePrefix + nonce + "|" +
                Convert.ToBase64String(bytes), out _, out _), "non-finite and out-of-bounds stat payloads are rejected");
        }
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, unchecked((int)0x7fffffff));
        Check(!CharacterStatsProtocol.TryReadResponse(CharacterStatsProtocol.ResponsePrefix + nonce + "|" +
            Convert.ToBase64String(bytes), out _, out _), "noncanonical NaNs cannot masquerade as unavailable components");
        Check(!CharacterStatsProtocol.TryReadResponse(reply[..^4], out _, out _) &&
            !CharacterStatsProtocol.TryReadResponse(reply + " ", out _, out _) &&
            !CharacterStatsProtocol.TryReadResponse(reply.Replace(nonce, "invalid"), out _, out _),
            "truncated, noncanonical and invalid-nonce stat frames are rejected");
        var rows = CharacterStatsDisplay.Main.Concat(CharacterStatsDisplay.Offensive).Concat(CharacterStatsDisplay.Defensive).ToArray();
        Check(rows.Select(row => row.Stat).Distinct().Count() == CharacterStatsProtocol.StatCount &&
            rows.Length == CharacterStatsProtocol.StatCount, "every transmitted native attribute appears exactly once in the three columns");
        string main = CharacterStatsDisplay.MainStats(new(values), new(150, 300, 75, 200));
        Check(main.Contains("Unavailable") && main.Contains("Character XP  +1.5%") &&
            main.Contains("Capture chance  +0.75%") && main.Contains("ALLOCATED - NOT ACTIVE"),
            "missing attributes and unapplied glyph rewards must not be presented as active character power");
        string decimalSeparator = System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
        Check(CharacterStatsDisplay.FormatNative(0.125f, "{0:0.##}%", true) == "12" + decimalSeparator + "5%" &&
            CharacterStatsDisplay.FormatNative(125f, "0.##", false) == "125",
            "native display metadata controls percent conversion instead of guessing a resistance unit");
    }
}