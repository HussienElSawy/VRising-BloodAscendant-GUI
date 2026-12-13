using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class VbloodPowerChecks
{
    internal static void Run()
    {
        CheckShardMenu();
        var state = new VbloodPowerState();
        state.Set(100, 10, 40);
        if (state.Read(49) != 100 || state.Read(50) != 0)
            throw new InvalidOperationException("A stale Vblood Power snapshot must disappear.");
        if (state.HudLabel(HudFamiliarState.Active, 49) != "VBlood Shared Power\n+1% HP / PP / SP / MS" ||
            state.HudLabel(HudFamiliarState.Active, 50) != "VBlood Shared Power\nSyncing")
            throw new InvalidOperationException("The HUD must show only a fresh authoritative aura bonus.");
        state.Set(1000, 60, 40);
        if (state.Read(70) != 1000 ||
            state.HudLabel(HudFamiliarState.Active, 70) != "VBlood Shared Power\n+10% HP / PP / SP / MS")
            throw new InvalidOperationException("Vblood Power must display the authoritative percentage and name.");
        state.Set(545, 70, 40);
        if (state.HudLabel(HudFamiliarState.Active, 75) != "VBlood Shared Power\n+5.45% HP / PP / SP / MS")
            throw new InvalidOperationException("The HUD must preserve fractional aura percentages.");
        state.Clear();
        if (state.Read(70) != 0 || state.HudLabel(HudFamiliarState.Active, 70) != "VBlood Shared Power\nSyncing")
            throw new InvalidOperationException("Disconnect/reset must remove Vblood Power.");
        state.Set(0, 80, 40);
        if (state.Read(90) != 0 ||
            state.HudLabel(HudFamiliarState.None, 90) != "VBlood Shared Power\nInactive" ||
            state.HudLabel(HudFamiliarState.Active, 90) != "VBlood Shared Power\nApplying..." ||
            state.HudLabel(HudFamiliarState.Unavailable, 90) != "VBlood Shared Power\nSyncing")
            throw new InvalidOperationException("Inactive/pending aura must not appear as an applied bonus.");
        foreach (int invalid in new[] { -1, 99, 1001 })
        {
            try { state.Set(invalid, 0, 40); }
            catch (ArgumentOutOfRangeException) { continue; }
            throw new InvalidOperationException("Invalid Vblood Power percentage accepted.");
        }
        var active = new HudStatusView(null, HudFamiliarState.Active, -123,
            FamiliarStats: new FamiliarStatsView(600.25f, 1200, 70, 71.5f, 4.5f));
        if (HudProgressDisplay.FamiliarStats(active, 3999) != "HP 600/1200  PP 70  SP 71.5\nMS 4.5" ||
            HudProgressDisplay.FamiliarStats(active, 4000) != "STATS SYNCING" ||
            HudProgressDisplay.FamiliarStats(active with { FamiliarStats = null }, 0) != "STATS UNAVAILABLE" ||
            HudProgressDisplay.FamiliarStats(active with { Familiar = HudFamiliarState.None, PrefabId = null }, 0) != "" ||
            HudProgressDisplay.FamiliarStats(null, 0) != "")
            throw new InvalidOperationException("HUD stats must reflect only fresh active familiar snapshots.");
    }

    private static void CheckShardMenu()
    {
        const string nonce = "0123456789ABCDEF";
        var boss = new ShardBossView(1233988687, 100, 20000, 15000);
        string frame = ShardBossProtocol.CreateResponse(nonce, new[] { boss });
        var state = new ShardBossMenuState();
        if (state.Receive(frame, 0)) throw new InvalidOperationException("Unsolicited shard menu settings were accepted.");
        state.Begin(nonce, 0);
        if (state.Receive(frame.Replace(nonce, "FEDCBA9876543210"), 1) ||
            !state.Receive(frame, 2) || state.Find(1233988687) != boss || state.Find(1295855316) is not null)
            throw new InvalidOperationException("Shard menu data must match the current nonce and exact prefab.");
        if (boss.Summary != "HP x2 | Movement x1.5" ||
            ShardBossMenuState.LevelLabel("Level 88", 100) != "Level 100" ||
            ShardBossMenuState.LevelLabel("<size=25>Level 88</size>", 100) != "<size=25>Level 100</size>" ||
            ShardBossMenuState.LevelLabel("Level 88 / Act 4", 100) != "Level 100 / Act 4" ||
            ShardBossMenuState.LevelLabel("Niveau 88", 100) != "Niveau 100" ||
            ShardBossMenuState.LevelLabel("<color=#888888>Level 88</color>", 100) != "<color=#888888>Level 100</color>" ||
            ShardBossMenuState.HasVisibleLevel("<size=25>??</size>") ||
            !ShardBossMenuState.HasVisibleLevel("<size=25>Level 88</size>") ||
            ShardBossMenuState.LevelLabel("??", 100) != "??" ||
            ShardBossMenuState.LevelLabel("Level 88", 0) != "Level 88")
            throw new InvalidOperationException("Native menu labels must preserve localization, markup and hidden/original levels.");
        state.Reset();
        if (state.Ready || state.Find(1233988687) is not null)
            throw new InvalidOperationException("Shard menu overrides survived a server change.");
        state.Begin(nonce, 0);
        state.Reset();
        if (state.Pending || state.Receive(frame, 1))
            throw new InvalidOperationException("Shard menu requests survived a server change.");
        state.Begin(nonce, 10);
        if (!state.Expire(5010) || state.Receive(frame, 5010))
            throw new InvalidOperationException("Expired shard menu requests were accepted.");
        state.Begin(nonce, 6000);
        if (!state.Receive(ShardBossProtocol.CreateResponse(nonce, Array.Empty<ShardBossView>()), 6001) ||
            state.Find(1233988687) is not null)
            throw new InvalidOperationException("Disabled tuning must preserve native menu values.");
        foreach (string invalid in new[] { frame.Replace(",20000,", ",9999,"),
            frame + ";1233988687,100,20000,15000", frame + "|extra", frame.Replace(",100,", ",256,"),
            frame.Replace(",100,", ",0100,"), frame.Replace(",15000", ",30001") })
            if (ShardBossProtocol.TryReadResponse(invalid, out _, out _))
                throw new InvalidOperationException("Invalid or duplicate shard menu settings were accepted.");
    }
}
