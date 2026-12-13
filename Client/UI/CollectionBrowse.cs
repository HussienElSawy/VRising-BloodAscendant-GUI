namespace BloodAscendant.Client.UI;

internal enum CollectionFilter { All, Captured, Uncaptured, Favorites }
internal enum CollectionSort { Catalog, CapturedFirst, FavoritesFirst }

internal static class CollectionBrowse
{
    internal static IReadOnlyList<FamiliarCollectionEntry> Filter(
        IReadOnlyList<FamiliarCollectionEntry> entries, CollectionFilter filter) =>
        entries.Where(entry => filter switch
        {
            CollectionFilter.All => true,
            CollectionFilter.Captured => entry.Captured,
            CollectionFilter.Uncaptured => !entry.Captured,
            CollectionFilter.Favorites => entry.Favorite,
            _ => throw new ArgumentOutOfRangeException(nameof(filter))
        }).ToArray();

    internal static IReadOnlyList<FamiliarCollectionEntry> Browse(
        IReadOnlyList<FamiliarCollectionEntry> entries, CollectionFilter filter, CollectionSort sort)
    {
        IReadOnlyList<FamiliarCollectionEntry> filtered = Filter(entries, filter);
        return sort switch
        {
            CollectionSort.Catalog => filtered,
            CollectionSort.CapturedFirst => filtered.OrderByDescending(entry => entry.Captured).ToArray(),
            CollectionSort.FavoritesFirst => filtered.OrderByDescending(entry => entry.Favorite).ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(sort))
        };
    }

    internal static int ClampPage(int page, int count, int pageSize)
    {
        if (page < 0 || count < 0 || pageSize <= 0) throw new ArgumentOutOfRangeException();
        return Math.Min(page, count == 0 ? 0 : (count - 1) / pageSize);
    }
}

internal sealed class CollectionBrowseState
{
    private readonly int _pageSize;
    private IReadOnlyList<FamiliarCollectionEntry>? _entries;

    internal CollectionBrowseState(int pageSize)
    {
        if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
        _pageSize = pageSize;
    }

    internal CollectionFilter Filter { get; private set; }
    internal CollectionSort Sort { get; private set; }
    internal int Page { get; private set; }
    internal IReadOnlyList<FamiliarCollectionEntry>? Entries => _entries;
    internal IReadOnlyList<FamiliarCollectionEntry>? Visible { get; private set; }
    internal int? InspectedPrefabId { get; private set; }
    internal FamiliarCollectionEntry? Inspected =>
        InspectedPrefabId is int id ? Visible?.FirstOrDefault(entry => entry.PrefabId == id) : null;
    internal int PageCount => Math.Max(1, ((Visible?.Count ?? 0) + _pageSize - 1) / _pageSize);
    internal int CapturedCount => _entries?.Count(entry => entry.Captured) ?? 0;
    internal bool CanPrevious => Visible is not null && Page > 0;
    internal bool CanNext => Visible is not null && Page + 1 < PageCount;

    internal void SetEntries(IReadOnlyList<FamiliarCollectionEntry>? entries, bool preservePage)
    {
        _entries = entries?.ToArray();
        Apply();
        if (!preservePage) Page = 0;
        else if (Visible is not null) Page = CollectionBrowse.ClampPage(Page, Visible.Count, _pageSize);
        ReconcileInspection();
    }

    internal bool SelectFilter(CollectionFilter filter)
    {
        if (_entries is null || filter == Filter || !Enum.IsDefined(filter)) return false;
        Filter = filter;
        Page = 0;
        Apply();
        ReconcileInspection();
        return true;
    }

    internal bool NextSort()
    {
        if (_entries is null) return false;
        Sort = (CollectionSort)(((int)Sort + 1) % 3);
        Page = 0;
        Apply();
        ReconcileInspection();
        return true;
    }

    internal bool PreviousPage()
    {
        if (!CanPrevious) return false;
        Page--;
        ReconcileInspection();
        return true;
    }

    internal bool NextPage()
    {
        if (!CanNext) return false;
        Page++;
        ReconcileInspection();
        return true;
    }

    internal FamiliarCollectionEntry? At(int slot)
    {
        int index = Page * _pageSize + slot;
        return slot < 0 || slot >= _pageSize || Visible is null || index >= Visible.Count ? null : Visible[index];
    }

    internal bool Inspect(int slot)
    {
        FamiliarCollectionEntry? entry = At(slot);
        if (entry is null || InspectedPrefabId == entry.PrefabId) return false;
        InspectedPrefabId = entry.PrefabId;
        return true;
    }

    internal void Reset()
    {
        _entries = null;
        Visible = null;
        Filter = CollectionFilter.All;
        Sort = CollectionSort.Catalog;
        Page = 0;
        InspectedPrefabId = null;
    }

    private void Apply() =>
        Visible = _entries is null ? null : CollectionBrowse.Browse(_entries, Filter, Sort);

    private void ReconcileInspection()
    {
        if (Enumerable.Range(0, _pageSize).Any(i => At(i)?.PrefabId == InspectedPrefabId && InspectedPrefabId.HasValue))
            return;
        InspectedPrefabId = At(0)?.PrefabId;
    }
}