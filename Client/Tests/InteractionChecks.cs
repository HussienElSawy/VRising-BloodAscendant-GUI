using BloodAscendant.Client.UI;
using BloodAscendant.Shared;

internal static class InteractionChecks
{
    private const int CharacterInfo = 1;
    private const int FullscreenMenu = 2;

    internal static void Run()
    {
        Navigation();
        MinimapLayout();
        HeaderArtworkGeometry();
        MinimapSymbols();
        HudDisplay();
        CollectionState();
        CollectionInspection();
        Diagnostics();
        InterfaceHost();
        Console.WriteLine("Client navigation and collection interaction checks passed.");
    }

    private static void HeaderArtworkGeometry()
    {
        Check(HeaderArtworkBounds.FromCorners((0, 0), (2, 4), (5, 2), (3, -2)) ==
            new HeaderArtworkBounds(0, -2, 5, 4),
            "rotated header artwork bounds include extrema from all four transformed corners");
        Check(HeaderArtworkBounds.FromCorners((12, 3), (4, 3), (4, 9), (12, 9)) ==
            new HeaderArtworkBounds(4, 3, 12, 9),
            "mirrored header artwork bounds remain ordered in parent coordinates");
    }

    private static void HudDisplay()
    {
        var skills = new HudSkillStatusView(25, 30, 15000, 1001, 8000, 5000, (1 << 24) | (1 << 29));
        Check(HudProgressDisplay.Skill(skills, BoardSkillSide.Offensive, 1000) ==
            new HudSkillRow(25, "Ring of Blood", "CD 14s") &&
            HudProgressDisplay.Skill(skills, BoardSkillSide.Defensive, 1000).Status == "CD 1s" &&
            HudProgressDisplay.Skill(skills, BoardSkillSide.Defensive, 1001).Status == "ACTIVE 4s" &&
            HudProgressDisplay.Skill(skills with { DefensiveActiveMilliseconds = 1000 },
                BoardSkillSide.Defensive, 1001).Status == "READY",
            "HUD uses authoritative independent cooldowns with upward rounding and active effects after cooldown");
        Check(HudProgressDisplay.Skill(null, BoardSkillSide.Defensive, 0).Status == "UNAVAILABLE" &&
            HudProgressDisplay.Skill(skills with { ReadySkillMask = 0 }, BoardSkillSide.Defensive, 0).Status == "UNAVAILABLE" &&
            HudProgressDisplay.Skill(skills, BoardSkillSide.Defensive, 3500).Status != "SYNCING" &&
            HudProgressDisplay.Skill(skills, BoardSkillSide.Defensive, 3501).Status == "SYNCING" &&
            HudProgressDisplay.Skill(default(HudSkillStatusView), BoardSkillSide.Offensive, 0).Name.EndsWith(": EMPTY"),
            "HUD distinguishes empty, unsupported and stale skills without false readiness");
        var beforeCap = new ProgressionView(89, 90, 75, 100, 0, 100, 0, 1000);
        var capped = new ProgressionView(90, 90, 0, 0, 7, 100, 250, 1000);
        var maxed = new ProgressionView(90, 90, 0, 0, 100, 100, 0, 0);
        Check(HudProgressDisplay.Track(beforeCap) == new HudProgressTrack("LEVEL", 89, 75, 100),
            "HUD shows character XP before the cap");
        Check(HudProgressDisplay.Track(capped) == new HudProgressTrack("PARAGON", 7, 250, 1000) &&
            HudProgressDisplay.Track(maxed) == new HudProgressTrack("PARAGON", 100, 0, 0),
            "HUD shows Paragon XP and its cap after the character cap");
        Check(HudProgressDisplay.Track(new ProgressionView(50, 50, 0, 0, 2, 100, 5, 100)) ==
            new HudProgressTrack("PARAGON", 2, 5, 100), "HUD follows the configured character cap");
        var firstParagon = new ProgressionView(90, 90, 0, 0, 0, 100, 250, 1000);
        Check(HudProgressDisplay.Title(beforeCap) == "Level 89" &&
            HudProgressDisplay.Title(firstParagon) == "Paragon 0" &&
            HudProgressDisplay.Title(capped with { ParagonLevel = 11 }) == "Paragon 11" &&
            HudProgressDisplay.Title(maxed) == "Paragon 100" &&
            HudProgressDisplay.Title(new ProgressionView(50, 50, 0, 0, 2, 100, 5, 100)) == "Paragon 2" &&
            HudProgressDisplay.Track(firstParagon).RequiredExperience == 1000,
            "HUD subtitle follows the XP track at the configured cap, including first and maximum Paragon ranks");
        Check(HudProgressDisplay.TopOffset(1080, 1, 700) == 396 &&
            HudProgressDisplay.TopOffset(2160, 2, 1400) == 396 &&
            HudProgressDisplay.TopOffset(1080, 1, 600) == 496 &&
            HudProgressDisplay.TopOffset(1080, 1, 0) + HudProgressDisplay.PanelHeight <= 1080,
            "right-side HUD follows notification height across canvas scales and remains inside the viewport");
        var inactive = new HudStatusView(capped, HudFamiliarState.None, null);
        var active = new HudStatusView(capped, HudFamiliarState.Active, -9);
        Check(HudProgressDisplay.Preferred(inactive, true, -123) == -123 &&
            HudProgressDisplay.Preferred(inactive, false, -123) is null &&
            HudProgressDisplay.Preferred(active, true, -123) is null &&
            HudProgressDisplay.Preferred(null, true, -123) is null,
            "preference is only offered when the server confirms no familiar is active");
        Check(HudProgressDisplay.Action(inactive, true, true, true, true) == new HudFamiliarAction(false, true) &&
            HudProgressDisplay.Action(active, true, false, true, false) == new HudFamiliarAction(true, true),
            "one HUD action switches to Summon when empty and Dismiss for any confirmed active familiar, even without a preference");
        Check(HudProgressDisplay.Action(active, false, true, true, true) == new HudFamiliarAction(true, false) &&
            HudProgressDisplay.Action(inactive, true, false, true, true) == new HudFamiliarAction(false, false) &&
            HudProgressDisplay.Action(active, true, true, false, false) == new HudFamiliarAction(true, false),
            "unauthorized actions and summon cooldowns retain the correct label but cannot execute");
        Check(HudProgressDisplay.Action(null, true, true, true, false) == new HudFamiliarAction(false, false) &&
            HudProgressDisplay.Action(null, true, true, true, true) == new HudFamiliarAction(true, false) &&
            HudProgressDisplay.Action(active with { Familiar = HudFamiliarState.Unavailable }, true, true, true, true) ==
                new HudFamiliarAction(true, false),
            "pending or unknown status preserves the last confirmed button mode without allowing either request");
    }

    private static void MinimapLayout()
    {
        var native = new[] { (X: 412f, Y: 199f), (X: 384f, Y: 227f), (X: 351f, Y: 249f) };
        var mirrored = new (float X, float Y)[native.Length];
        for (int i = 0; i < native.Length; i++)
        {
            Check(MinimapControlLayout.TryPosition(296, native[i].X, native[i].Y, 0.8f, 500, 300, 24,
                out float x, out float y) &&
                Math.Abs(x * 0.8f - (592 - native[i].X)) < 0.01f &&
                Math.Abs(y * 0.8f - native[i].Y) < 0.01f,
                "each shortcut mirrors its corresponding native button, including screen scale");
            mirrored[i] = (x, y);
        }
        for (int i = 1; i < native.Length; i++)
        {
            double nativeDistance = Math.Sqrt(Math.Pow(native[i].X - native[i - 1].X, 2) +
                Math.Pow(native[i].Y - native[i - 1].Y, 2));
            double actualDistance = 0.8 * Math.Sqrt(Math.Pow(mirrored[i].X - mirrored[i - 1].X, 2) +
                Math.Pow(mirrored[i].Y - mirrored[i - 1].Y, 2));
            Check(Math.Abs(actualDistance - nativeDistance) < 0.01,
                "shortcut spacing matches the actual native controls");
        }
        Check(!MinimapControlLayout.TryPosition(100, 200, 50, 1, 1536, 864, 24, out _, out _) &&
            !MinimapControlLayout.TryPosition(float.NaN, 200, 50, 1, 1536, 864, 24, out _, out _) &&
            !MinimapControlLayout.TryPosition(100, 150, 50, 0, 1536, 864, 24, out _, out _) &&
            !MinimapControlLayout.TryPosition(100, float.PositiveInfinity, 50, 1, 1536, 864, 24, out _, out _) &&
            !MinimapControlLayout.TryPosition(100, 150, 50, 1, 1536, 864, 0, out _, out _),
            "invalid or off-screen minimap geometry leaves the fallback available");
    }

    private static void MinimapSymbols()
    {
        Check(MinimapSymbolShape.Contains(MenuSection.Collection, 12, 8) &&
            MinimapSymbolShape.Contains(MenuSection.Collection, 10.3f, 16) &&
            !MinimapSymbolShape.Contains(MenuSection.Collection, 12, 20),
            "familiar icon has a pad and separate toes");
        Check(MinimapSymbolShape.Contains(MenuSection.Board, 12, 12) &&
            MinimapSymbolShape.Contains(MenuSection.Board, 5, 12) &&
            !MinimapSymbolShape.Contains(MenuSection.Board, 10, 15),
            "board icon has connected nodes and open spaces");
        Check(MinimapSymbolShape.Contains(MenuSection.Settings, 12, 18) &&
            MinimapSymbolShape.Contains(MenuSection.Settings, 12, 21) &&
            MinimapSymbolShape.Contains(MenuSection.Settings, 17.65f, 17.65f) &&
            !MinimapSymbolShape.Contains(MenuSection.Settings, 12, 12) &&
            !MinimapSymbolShape.Contains(MenuSection.Settings, 19.39f, 15.06f) &&
            !MinimapSymbolShape.Contains(MenuSection.Settings, 12, 22),
            "settings icon has a hollow center, ring and separated gear teeth");
    }

    private static void CollectionInspection()
    {
        var browse = new CollectionBrowseState(2);
        var entries = Enumerable.Range(1, 4)
            .Select(id => new FamiliarCollectionEntry(id, "F" + id, id != 3, false, false)).ToArray();
        browse.SetEntries(entries, false);
        Check(browse.Inspected?.PrefabId == 1 && browse.Inspect(1) && browse.Inspected?.PrefabId == 2 &&
            !browse.Inspect(2), "inspection changes independently of saved preference and stays within the page");
        browse.SetEntries(entries.Select(entry => entry with { Selected = entry.PrefabId == 1 }).ToArray(), true);
        Check(browse.Inspected?.PrefabId == 2 && !browse.Inspected.Selected,
            "snapshot updates preserve the inspected familiar without changing preference");
        Check(browse.NextPage() && browse.Inspected?.PrefabId == 3 && browse.Inspect(1) &&
            browse.Inspected?.PrefabId == 4, "page changes select a visible entry");
        Check(browse.SelectFilter(CollectionFilter.Uncaptured) && browse.Inspected?.PrefabId == 3,
            "filter changes cannot leave a hidden familiar inspected");
        browse.SetEntries(Array.Empty<FamiliarCollectionEntry>(), true);
        Check(browse.Inspected is null && browse.InspectedPrefabId is null && !browse.Inspect(0),
            "empty snapshots clear inspection");
        browse.Reset();
        Check(browse.Inspected is null, "reset clears the inspected familiar");
    }

    private static void Navigation()
    {
        var settings = new MenuNavigation();
        Check(settings.TryOpenHud(MenuSection.Settings) && settings.Section == MenuSection.Settings &&
            settings.TrySelect(MenuSection.Board) && settings.TrySelect(MenuSection.Settings),
            "Settings opens from its minimap shortcut and remains selectable as a tab");
        var menu = new MenuNavigation();
        Check(!menu.LauncherVisible && !menu.TryOpen() && !menu.TrySelect(MenuSection.Board),
            "menu must stay closed outside eligible native menus");
        Check(!menu.UpdateNativeMenu(true, CharacterInfo) && menu.LauncherVisible, "launcher shows in character menu");
        Check(menu.TryOpen() && menu.IsOpen && !menu.LauncherVisible && menu.Section == MenuSection.Progression,
            "opening shows the default section and hides the launcher");
        Check(menu.TrySelect(MenuSection.Collection) && menu.Section == MenuSection.Collection &&
            !menu.TrySelect((MenuSection)99) && menu.Section == MenuSection.Collection,
            "tab selection must accept only defined sections");
        Check(!menu.UpdateNativeMenu(true, CharacterInfo) && menu.IsOpen, "an unchanged native menu keeps the window open");
        Check(menu.UpdateNativeMenu(true, FullscreenMenu) && !menu.IsOpen && menu.LauncherVisible,
            "switching native menus closes the window");
        Check(!menu.TrySelect(MenuSection.Board) && menu.Section == MenuSection.Collection,
            "closed menus ignore tab selection");
        Check(menu.TryOpen() && menu.Section == MenuSection.Collection, "reopening restores the last section");
        Check(menu.UpdateNativeMenu(false, 0) && !menu.IsOpen && !menu.LauncherVisible && !menu.TryOpen(),
            "leaving eligible native menus closes and hides the menu");
        menu.UpdateNativeMenu(true, CharacterInfo);
        menu.TryOpen();
        menu.Close();
        Check(!menu.IsOpen && menu.LauncherVisible, "closing returns to the launcher");
        menu.Reset();
        Check(!menu.IsOpen && !menu.LauncherVisible && menu.Section == MenuSection.Progression,
            "reset clears navigation state");
        Check(menu.TryOpenHud(MenuSection.Collection) && menu.IsOpen && menu.Section == MenuSection.Collection,
            "HUD shortcuts open directly without a native character menu");
        Check(!menu.UpdateNativeMenu(false, 0) && menu.IsOpen,
            "a standalone HUD menu remains open while the native menu stays closed");
        Check(menu.UpdateNativeMenu(true, CharacterInfo) && !menu.IsOpen,
            "opening a native menu closes the standalone overlay");
        Check(!menu.TryOpenHud((MenuSection)99), "unknown HUD sections are rejected");
        Check(menu.TryOpenHud(MenuSection.Board), "HUD shortcuts work with a native menu already open");
        menu.Close();
        Check(!menu.IsOpen, "closing a HUD menu clears its standalone state");
    }

    private static void CollectionState()
    {
        var browse = new CollectionBrowseState(2);
        Check(!browse.SelectFilter(CollectionFilter.Captured) && !browse.NextSort() && !browse.NextPage() &&
            browse.At(0) is null && browse.PageCount == 1, "actions before a snapshot are ignored");

        var entries = Enumerable.Range(1, 5)
            .Select(id => new FamiliarCollectionEntry(id, "F" + id, id != 2, id == 5, false))
            .ToArray();
        browse.SetEntries(entries, false);
        Check(browse.PageCount == 3 && browse.CapturedCount == 4 && browse.At(0)?.PrefabId == 1 &&
            browse.At(2) is null && browse.At(-1) is null && !browse.CanPrevious, "first page is bounded");
        Check(browse.NextPage() && browse.NextPage() && !browse.NextPage() && browse.Page == 2 &&
            browse.At(0)?.PrefabId == 5 && browse.At(1) is null, "last page is bounded");

        Check(browse.SelectFilter(CollectionFilter.Captured) && browse.Page == 0 && browse.Visible!.Count == 4 &&
            !browse.SelectFilter(CollectionFilter.Captured) && !browse.SelectFilter((CollectionFilter)99),
            "filter changes reset the page and ignore repeated or unknown filters");
        Check(browse.NextPage() && browse.NextSort() && browse.Sort == CollectionSort.CapturedFirst && browse.Page == 0,
            "sort changes reset the page");
        Check(browse.NextSort() && browse.Sort == CollectionSort.FavoritesFirst && browse.At(0)?.PrefabId == 5 &&
            browse.NextSort() && browse.Sort == CollectionSort.Catalog, "sort cycles through all orders");

        browse.NextPage();
        browse.SetEntries(entries.Select(entry => entry with { Selected = entry.PrefabId == 3 }).ToArray(), true);
        Check(browse.Page == 1 && browse.Filter == CollectionFilter.Captured, "a refreshed snapshot preserves page and filter");
        browse.SetEntries(null, true);
        Check(browse.Visible is null && browse.Page == 1 && !browse.NextPage() && browse.At(0) is null,
            "loading keeps the page without exposing stale entries");
        browse.SetEntries(entries.Take(2).ToArray(), true);
        Check(browse.Page == 0 && browse.At(0)?.PrefabId == 1 && browse.At(1) is null,
            "a smaller snapshot clamps the page");
        browse.Reset();
        Check(browse.Entries is null && browse.Filter == CollectionFilter.All && browse.Sort == CollectionSort.Catalog &&
            browse.Page == 0, "reset clears browsing state");
    }

    private static void InterfaceHost()
    {
        var host = new InterfaceHostState();
        Check(host.OnCanvas(false, true, true, false, 0) == InterfaceHostAction.Ignore &&
            host.OnCanvas(true, false, true, false, 0) == InterfaceHostAction.Ignore &&
            host.OnCanvas(true, true, false, false, 0) == InterfaceHostAction.Ignore,
            "interface waits for game data, the bound world and a canvas");
        Check(host.OnCanvas(true, true, true, false, 1) == InterfaceHostAction.Create, "first valid canvas creates the interface");
        host.Succeeded();
        Check(host.ShouldTick(true) && !host.ShouldTick(false), "updates run only while the view exists");
        for (int frame = 0; frame < 3; frame++)
            Check(host.OnCanvas(true, true, true, true, 2 + frame) == InterfaceHostAction.Ignore,
                "repeated or additional canvas callbacks must not rebuild a live interface");
        Check(host.OnCanvas(true, true, true, false, 3) == InterfaceHostAction.Create && !host.Created,
            "a destroyed interface is rebuilt immediately");
        host.Failed();
        Check(host.OnCanvas(true, true, true, false, 10) == InterfaceHostAction.Ignore &&
            host.OnCanvas(true, true, true, false, 3 + InterfaceHostState.RetrySeconds) == InterfaceHostAction.Create,
            "failed creation retries only after the retry interval");
        host.Succeeded();
        host.Reset();
        Check(!host.Created && !host.ShouldTick(true) && host.OnCanvas(true, true, true, false, 0) == InterfaceHostAction.Create,
            "reset allows creation for a new world");
    }

    private static void Diagnostics()
    {
        var log = new LifecycleDiagnostics(2);
        Check(log.Transition("menu", "None") == "[Diagnostics] menu: None" && log.Transition("menu", "None") is null,
            "diagnostics report a state once");
        Check(log.Transition("canvas", "ready") != null, "channels are independent");
        Check(log.Transition("menu", "CharacterInfo") != null && log.Transition("menu", "None")!.Contains("suppressed") &&
            log.Transition("menu", "CharacterInfo") is null, "diagnostics stop after the per-channel cap");
        log.Clear("canvas");
        Check(log.Transition("canvas", "ready") != null, "cleared channels report their state again");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}