using BloodAscendant.Client.UI;

VbloodPowerChecks.Run();
var entries = new[]
{
    new FamiliarCollectionEntry(1, "First", true, false, false),
    new FamiliarCollectionEntry(2, "Second", false, false, false),
    new FamiliarCollectionEntry(3, "Third", true, true, true)
};

static void Ids(IReadOnlyList<FamiliarCollectionEntry> actual, params int[] expected)
{
    if (!actual.Select(entry => entry.PrefabId).SequenceEqual(expected))
        throw new Exception("Collection filter returned unexpected entries.");
}

Ids(CollectionBrowse.Filter(entries, CollectionFilter.All), 1, 2, 3);
Ids(CollectionBrowse.Filter(entries, CollectionFilter.Captured), 1, 3);
Ids(CollectionBrowse.Filter(entries, CollectionFilter.Uncaptured), 2);
Ids(CollectionBrowse.Filter(entries, CollectionFilter.Favorites), 3);
Ids(CollectionBrowse.Filter(Array.Empty<FamiliarCollectionEntry>(), CollectionFilter.Favorites));
Ids(CollectionBrowse.Browse(entries, CollectionFilter.All, CollectionSort.Catalog), 1, 2, 3);
Ids(CollectionBrowse.Browse(entries, CollectionFilter.All, CollectionSort.CapturedFirst), 1, 3, 2);
Ids(CollectionBrowse.Browse(entries, CollectionFilter.All, CollectionSort.FavoritesFirst), 3, 1, 2);
Ids(CollectionBrowse.Browse(entries, CollectionFilter.Captured, CollectionSort.FavoritesFirst), 3, 1);
Ids(CollectionBrowse.Browse(entries, CollectionFilter.Uncaptured, CollectionSort.FavoritesFirst), 2);
Ids(CollectionBrowse.Browse(Array.Empty<FamiliarCollectionEntry>(), CollectionFilter.All, CollectionSort.CapturedFirst));
var orderState = new CollectionBrowseState(3);
var huntOrder = new[] { entries[2], entries[1], entries[0] };
orderState.SetEntries(huntOrder, false);
if (orderState.Sort != CollectionSort.Catalog)
    throw new Exception("Summons must default to catalog order.");
Ids(orderState.Visible!, 3, 2, 1);
orderState.NextSort();
Ids(orderState.Visible!, 3, 1, 2);
orderState.SetEntries(new[] { entries[2], entries[1] with { Captured = true }, entries[0] }, true);
Ids(orderState.Visible!, 3, 2, 1);
orderState.NextSort();
Ids(orderState.Visible!, 3, 2, 1);
orderState.SetEntries(new[] { entries[2] with { Favorite = false }, entries[1] with { Captured = true },
    entries[0] with { Favorite = true } }, true);
Ids(orderState.Visible!, 1, 3, 2);
orderState.NextSort();
Ids(orderState.Visible!, 3, 2, 1);
var multipleFavorites = new[]
{
    new FamiliarCollectionEntry(4, "Fourth", true, true, false),
    entries[1], entries[2], entries[0]
};
Ids(CollectionBrowse.Browse(multipleFavorites, CollectionFilter.All, CollectionSort.FavoritesFirst), 4, 3, 2, 1);
if (entries[0].PrefabId != 1 || entries[1].PrefabId != 2 || entries[2].PrefabId != 3)
    throw new Exception("Collection browsing changed the snapshot order.");
if (CollectionBrowse.ClampPage(3, 0, 6) != 0 ||
    CollectionBrowse.ClampPage(3, 7, 6) != 1 ||
    CollectionBrowse.ClampPage(0, 12, 6) != 0)
    throw new Exception("Collection page did not clamp correctly.");

Console.WriteLine("Client collection browsing checks passed.");
SyncChecks.Run();
SigilActionChecks.Run();
BoardInspectionChecks.Run();
BoardMapChecks.Run();
BoardSkillChecks.Run();
InteractionChecks.Run();
BloodMoonTintChecks.Run();
TeleportChecks.Run();
FamiliarReceiptChecks.Run();
PortraitLoadingChecks.Run();
CredentialRetryChecks.Run();
ProgressRefreshChecks.Run();
