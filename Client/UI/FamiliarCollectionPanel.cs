using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using BloodAscendant.Shared;

namespace BloodAscendant.Client.UI;

internal static class FamiliarCollectionPanel
{
    private const int PageSize = 10;
    private const int Columns = 5;
    private static readonly Color Ink = AscendantTheme.Ink;
    private static readonly Color Surface = AscendantTheme.Surface;
    private static readonly Color Border = AscendantTheme.Border;
    private static readonly Color Gold = AscendantTheme.Gold;
    private static readonly Color Parchment = AscendantTheme.Text;
    private static readonly Color Muted = AscendantTheme.Muted;
    private static GameObject? _panel;
    private static GameObject? _status;
    private static TextMeshProUGUI? _statusText;
    private static GameObject? _grid;
    private static TextMeshProUGUI? _pageLabel;
    private static Button? _previous;
    private static Button? _next;
    private static Button? _refresh;
    private static Button? _dismiss;
    private static GameObject? _details;
    private static Image? _detailPortrait;
    private static TextMeshProUGUI? _detailMissing;
    private static TextMeshProUGUI? _detailName;
    private static TextMeshProUGUI? _detailState;
    private static TextMeshProUGUI? _detailProgress;
    private static Image? _progressFill;
    private static TextMeshProUGUI? _detailHint;
    private static TextMeshProUGUI? _notice;
    private static Button? _prefer;
    private static TextMeshProUGUI? _preferLabel;
    private static Button? _summon;
    private static readonly Dictionary<CollectionFilter, Button> FilterButtons = new();
    private static Button? _sortButton;
    private static TextMeshProUGUI? _sortLabel;
    private static readonly List<Card> Cards = new();
    private static readonly int[] RenderedIds = new int[PageSize];
    private static readonly CollectionBrowseState Browse = new(PageSize);
    private static IReadOnlyList<FamiliarCollectionEntry>? _entries => Browse.Entries;
    private static IReadOnlyList<FamiliarCollectionEntry>? _visibleEntries => Browse.Visible;
    private static CollectionFilter _filter => Browse.Filter;
    private static CollectionSort _sort => Browse.Sort;
    private static int _page => Browse.Page;
    private static int _layer;
    private static bool _serverConnected;
    private static bool _syncEnabled;
    private static bool _actionsEnabled;
    private static string? _syncStatus;
    private static string? _familiarWarning;
    private static int _lastVisualFrame = -1;
    internal static bool IsVisible => _panel != null && _panel.activeSelf;

    private sealed record Card(GameObject Root, Image Frame, Image Background, Image Portrait, GameObject LockedOverlay,
        TextMeshProUGUI Name, TextMeshProUGUI State, TextMeshProUGUI MissingPortrait, Button Inspect,
        Button Favorite, Image FavoriteIcon);

    public static void Create(Transform parent)
    {
        if (_panel != null)
        {
            throw new InvalidOperationException("The familiar collection interface already exists.");
        }

        _layer = parent.gameObject.layer;
        _panel = CreateElement("BloodAscendant_CollectionPanel", parent);
        RectTransform panelRect = _panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        _status = CreateElement("CollectionStatus", _panel.transform);
        _status.AddComponent<Image>().color = Ink;
        SetAnchors(_status, 0.02f, 0.16f, 0.65f, 0.84f);
        _statusText = AddText(_status.transform, "Message",
            "SUMMONS UNAVAILABLE\n\nCombat summoning is unavailable.", 18,
            TextAlignmentOptions.Center);
        _statusText.color = Muted;

        _grid = CreateElement("CollectionGrid", _panel.transform);
        _grid.AddComponent<Image>().color = Color.clear;
        SetAnchors(_grid, 0.02f, 0.16f, 0.65f, 0.84f);
        for (int i = 0; i < PageSize; i++)
        {
            Cards.Add(CreateCard(_grid.transform, i));
        }

        GameObject navigation = CreateElement("Navigation", _panel.transform);
        navigation.AddComponent<Image>().color = Color.clear;
        SetAnchors(navigation, 0.02f, 0.065f, 0.65f, 0.14f);
        _previous = AddButton(navigation.transform, "Previous", "PREVIOUS", 0, 0.22f, (UnityAction)PreviousPage);
        _next = AddButton(navigation.transform, "Next", "NEXT", 0.78f, 1, (UnityAction)NextPage);
        _pageLabel = AddText(navigation.transform, "Page", "", 12, TextAlignmentOptions.Center);
        _pageLabel.color = Muted;
        SetAnchors(_pageLabel.gameObject, 0.23f, 0, 0.77f, 1);
        GameObject toolbar = CreateElement("Toolbar", _panel.transform);
        toolbar.AddComponent<RectTransform>();
        SetAnchors(toolbar, 0.02f, 0.865f, 0.98f, 0.98f);
        TextMeshProUGUI heading = AddText(toolbar.transform, "Heading", "V BLOOD\nSUMMONS",
            15, TextAlignmentOptions.Left);
        heading.color = Parchment;
        SetAnchors(heading.gameObject, 0.005f, 0, 0.18f, 1);
        CollectionFilter[] filters = { CollectionFilter.All, CollectionFilter.Captured,
            CollectionFilter.Uncaptured, CollectionFilter.Favorites };
        for (int i = 0; i < filters.Length; i++)
        {
            CollectionFilter filter = filters[i];
            Button button = AddButton(toolbar.transform, filter.ToString(), filter.ToString().ToUpperInvariant(),
                0.19f + i * 0.115f, 0.19f + (i + 1) * 0.115f - 0.008f,
                (UnityAction)(() => SelectFilter(filter)));
            FilterButtons.Add(filter, button);
        }
        _sortButton = AddButton(toolbar.transform, "Sort", "", 0.66f, 0.85f, (UnityAction)NextSort);
        _sortLabel = _sortButton.GetComponentInChildren<TextMeshProUGUI>();
        _refresh = AddButton(toolbar.transform, "Refresh", "REFRESH", 0.86f, 1, (UnityAction)RefreshSnapshot);
        CreateDetails(_panel.transform);
        _notice = AddText(_panel.transform, "Notice", "", 11, TextAlignmentOptions.Center);
        _notice.color = Muted;
        SetAnchors(_notice.gameObject, 0.02f, 0.005f, 0.98f, 0.055f);
        Refresh();
        _panel.SetActive(false);
    }

    internal static void SetEntries(IReadOnlyList<FamiliarCollectionEntry> entries, bool preservePage = false)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Any(entry => entry is null || entry.PrefabId == 0 ||
                string.IsNullOrWhiteSpace(entry.Name) || (!entry.Captured && entry.Selected)) ||
            entries.Select(entry => entry.PrefabId).Distinct().Count() != entries.Count ||
            entries.Count(entry => entry.Selected) > 1)
        {
            throw new ArgumentException("Collection entries contain invalid IDs, names, or ownership state.", nameof(entries));
        }

        Browse.SetEntries(entries, preservePage);
        Refresh();
    }

    internal static void SetFamiliarProgress(IReadOnlyList<FamiliarProgressView> progress)
    {
        if (_entries is null) return;
        var byPrefab = progress.ToDictionary(value => value.PrefabId);
        SetEntries(_entries.Select(entry => entry with
        {
            Progress = entry.Captured && byPrefab.TryGetValue(entry.PrefabId, out FamiliarProgressView state)
                ? state : null
        }).ToArray(), true);
    }

    internal static void MarkActionsEnabled()
    {
        SetActionsEnabled(true);
    }

    internal static void SetActionsEnabled(bool enabled)
    {
        _actionsEnabled = enabled;
        Refresh();
    }

    internal static void MarkActionPending()
    {
        if (_pageLabel != null) _pageLabel.text = "UPDATING...";
        if (_previous != null) _previous.interactable = false;
        if (_next != null) _next.interactable = false;
        if (_refresh != null) _refresh.interactable = false;
        if (_dismiss != null) _dismiss.interactable = false;
        foreach (Button button in FilterButtons.Values) button.interactable = false;
        if (_sortButton != null) _sortButton.interactable = false;
        if (_prefer != null) _prefer.interactable = false;
        if (_summon != null) _summon.interactable = false;
        foreach (Card card in Cards)
        {
            card.Inspect.interactable = false;
            card.Favorite.interactable = false;
        }
    }

    internal static void RefreshFamiliarControls() => Refresh();

    internal static void SetFamiliarWarning(string warning)
    {
        _familiarWarning = warning;
        Refresh();
    }

    internal static void MarkServerConnected()
    {
        _serverConnected = true;
        Refresh();
    }

    internal static void MarkSyncEnabled()
    {
        _syncEnabled = true;
        _syncStatus ??= "SUMMONS READY\n\nOpen the panel to request your summons.";
        if (_panel != null && _panel.activeInHierarchy) CollectionSync.Request();
        Refresh();
    }

    internal static void MarkSyncLoading()
    {
        Browse.SetEntries(null, true);
        _syncStatus = "LOADING SUMMONS...";
        Refresh();
    }

    internal static void MarkSyncError(string? status = null)
    {
        Browse.SetEntries(null, true);
        _syncStatus = status ?? "SUMMONS UNAVAILABLE\n\nUse REFRESH to retry.";
        Refresh();
    }

    public static void Reset()
    {
        DestroyView();
        Browse.Reset();
        _serverConnected = false;
        _syncEnabled = false;
        _actionsEnabled = false;
        _syncStatus = null;
        _familiarWarning = null;
    }

    internal static void DestroyView()
    {
        if (_panel != null)
        {
            UnityEngine.Object.Destroy(_panel);
            _panel = null;
        }
        _status = null;
        _statusText = null;
        _grid = null;
        _pageLabel = null;
        _previous = null;
        _next = null;
        _refresh = null;
        _dismiss = null;
        _details = null;
        _detailPortrait = null;
        _detailMissing = null;
        _detailName = null;
        _detailState = null;
        _detailProgress = null;
        _progressFill = null;
        _detailHint = null;
        _notice = null;
        _prefer = null;
        _preferLabel = null;
        _summon = null;
        FilterButtons.Clear();
        _sortButton = null;
        _sortLabel = null;
        _lastVisualFrame = -1;
        Cards.Clear();
        Array.Clear(RenderedIds, 0, RenderedIds.Length);
        GrayscalePortraits.Reset();
    }

    private static Card CreateCard(Transform parent, int index)
    {
        int column = index % Columns;
        int row = index / Columns;
        float left = column / (float)Columns + 0.008f;
        float right = (column + 1) / (float)Columns - 0.008f;
        float top = 1f - row / 2f - 0.015f;
        float bottom = 1f - (row + 1) / 2f + 0.015f;

        GameObject root = CreateElement($"Boss{index}", parent);
        Image frame = root.AddComponent<Image>();
        frame.color = Border;
        SetAnchors(root, left, bottom, right, top);
        Button inspect = root.AddComponent<Button>();
        inspect.targetGraphic = frame;
        inspect.transition = Selectable.Transition.None;
        inspect.onClick.AddListener((UnityAction)(() => InspectEntry(index)));
        GameObject interior = CreateElement("Interior", root.transform);
        Image interiorImage = interior.AddComponent<Image>();
        AscendantArt.Surface(interiorImage);
        interiorImage.color = Ink;
        interiorImage.raycastTarget = false;
        SetAnchors(interior, 0.012f, 0.008f, 0.988f, 0.992f);
        GameObject portraitViewport = CreateElement("PortraitViewport", interior.transform);
        portraitViewport.AddComponent<RectTransform>();
        portraitViewport.AddComponent<RectMask2D>();
        SetAnchors(portraitViewport, 0.04f, 0.19f, 0.96f, 0.97f);
        GameObject portraitObject = CreateElement("Portrait", portraitViewport.transform);
        Image portrait = portraitObject.AddComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        SetAnchors(portraitObject, 0, 0, 1, 1);

        GameObject overlay = CreateElement("LockedOverlay", portraitViewport.transform);
        Image overlayImage = overlay.AddComponent<Image>();
        overlayImage.color = new Color(0, 0, 0, 0.25f);
        overlayImage.raycastTarget = false;
        SetAnchors(overlay, 0, 0, 1, 1);

        TextMeshProUGUI missing = AddText(portraitViewport.transform, "MissingPortrait",
            "LOADING\nPORTRAIT", 12, TextAlignmentOptions.Center);
        missing.color = Muted;
        TextMeshProUGUI name = AddText(interior.transform, "Name", "", 13, TextAlignmentOptions.Center);
        name.color = Parchment;
        SetAnchors(name.gameObject, 0.04f, 0.075f, 0.96f, 0.19f);
        TextMeshProUGUI state = AddText(interior.transform, "State", "", 10, TextAlignmentOptions.Center);
        state.color = Muted;
        SetAnchors(state.gameObject, 0.04f, 0.005f, 0.96f, 0.075f);
        GameObject favorite = CreateElement("FavoriteStar", portraitViewport.transform);
        Image favoriteIcon = favorite.AddComponent<Image>();
        AscendantArt.Star(favoriteIcon);
        RectTransform starRect = favorite.GetComponent<RectTransform>();
        starRect.anchorMin = starRect.anchorMax = starRect.pivot = Vector2.one;
        starRect.anchoredPosition = new Vector2(-4, -4);
        starRect.sizeDelta = new Vector2(26, 26);
        Button star = favorite.AddComponent<Button>();
        star.targetGraphic = favoriteIcon;
        star.transition = Selectable.Transition.None;
        star.onClick.AddListener((UnityAction)(() => FavoriteEntry(index)));
        AscendantArt.Button(frame);
        return new Card(root, frame, interiorImage, portrait, overlay, name, state, missing, inspect, star, favoriteIcon);
    }

    private static void CreateDetails(Transform parent)
    {
        GameObject frame = CreateElement("DetailFrame", parent);
        Image detailFrame = frame.AddComponent<Image>();
        detailFrame.color = Border;
        AscendantArt.Button(detailFrame);
        SetAnchors(frame, 0.67f, 0.16f, 0.98f, 0.84f);
        _details = CreateElement("Details", frame.transform);
        Image details = _details.AddComponent<Image>();
        details.color = Ink;
        AscendantArt.Surface(details);
        SetAnchors(_details, 0.008f, 0.006f, 0.992f, 0.994f);

        GameObject portraitViewport = CreateElement("PortraitViewport", _details.transform);
        portraitViewport.AddComponent<RectTransform>();
        portraitViewport.AddComponent<RectMask2D>();
        SetAnchors(portraitViewport, 0.045f, 0.71f, 0.36f, 0.96f);
        GameObject portrait = CreateElement("Portrait", portraitViewport.transform);
        _detailPortrait = portrait.AddComponent<Image>();
        _detailPortrait.preserveAspect = true;
        _detailPortrait.raycastTarget = false;
        AscendantTheme.Outline(portrait);
        SetAnchors(portrait, 0, 0, 1, 1);
        _detailMissing = AddText(portraitViewport.transform, "MissingPortrait", "", 11, TextAlignmentOptions.Center);
        _detailMissing.color = Muted;
        _detailName = AddText(_details.transform, "Name", "", 19, TextAlignmentOptions.Left);
        _detailName.color = Parchment;
        SetAnchors(_detailName.gameObject, 0.39f, 0.84f, 0.95f, 0.96f);
        _detailState = AddText(_details.transform, "State", "", 12, TextAlignmentOptions.TopLeft);
        _detailState.color = Gold;
        SetAnchors(_detailState.gameObject, 0.39f, 0.71f, 0.95f, 0.84f);
        GameObject divider = CreateElement("Divider", _details.transform);
        divider.AddComponent<Image>().color = Border;
        SetAnchors(divider, 0.045f, 0.68f, 0.955f, 0.684f);
        _detailProgress = AddText(_details.transform, "Progress", "", 13, TextAlignmentOptions.Left);
        _detailProgress.color = Parchment;
        SetAnchors(_detailProgress.gameObject, 0.055f, 0.555f, 0.945f, 0.66f);
        GameObject track = CreateElement("ProgressTrack", _details.transform);
        track.AddComponent<Image>().color = Surface;
        AscendantTheme.Outline(track);
        SetAnchors(track, 0.055f, 0.525f, 0.945f, 0.545f);
        GameObject fill = CreateElement("ProgressFill", track.transform);
        _progressFill = fill.AddComponent<Image>();
        _progressFill.color = Gold;
        SetAnchors(fill, 0, 0, 0, 1);
        _detailHint = AddText(_details.transform, "Hint", "", 12, TextAlignmentOptions.TopLeft);
        _detailHint.color = Muted;
        SetAnchors(_detailHint.gameObject, 0.055f, 0.34f, 0.945f, 0.49f);

        _prefer = AddButton(_details.transform, "Prefer", "PREFER", 0.045f, 0.49f, (UnityAction)PreferInspected);
        SetAnchors(_prefer.gameObject, 0.045f, 0.225f, 0.955f, 0.32f);
        _preferLabel = _prefer.GetComponentInChildren<TextMeshProUGUI>();
        _summon = AddButton(_details.transform, "Summon", "SUMMON", 0.045f, 0.955f, (UnityAction)SummonInspected);
        SetAnchors(_summon.gameObject, 0.045f, 0.12f, 0.955f, 0.21f);
        _dismiss = AddButton(_details.transform, "Dismiss", "DISMISS", 0.045f, 0.955f, (UnityAction)DismissFamiliar);
        SetAnchors(_dismiss.gameObject, 0.045f, 0.02f, 0.955f, 0.105f);
    }

    private static Button AddButton(Transform parent, string name, string text, float left, float right, UnityAction click)
    {
        GameObject root = CreateElement(name, parent);
        Image image = root.AddComponent<Image>();
        image.color = AscendantTheme.Button;
        AscendantArt.Button(image);
        SetAnchors(root, left, 0, right, 1);
        TextMeshProUGUI label = AddText(root.transform, "Label", text, 12, TextAlignmentOptions.Center);
        label.color = Parchment;
        Button button = root.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(click);
        return button;
    }

    private static void Refresh()
    {
        if (_status == null || _statusText == null || _grid == null ||
            _pageLabel == null || _previous == null || _next == null ||
            _refresh == null || _dismiss == null || _sortButton == null || _sortLabel == null ||
            _details == null || _detailPortrait == null || _detailMissing == null || _detailName == null ||
            _detailState == null || _detailProgress == null || _progressFill == null || _detailHint == null ||
            _notice == null || _prefer == null || _preferLabel == null || _summon == null)
        {
            return;
        }

        bool available = _visibleEntries != null;
        int count = _visibleEntries?.Count ?? 0;
        bool portraitsChanged = Enumerable.Range(0, PageSize).Any(i =>
            RenderedIds[i] != (Browse.At(i)?.PrefabId ?? 0));
        if (portraitsChanged)
        {
            foreach (Card card in Cards) card.Portrait.sprite = null;
            _detailPortrait.sprite = null;
            GrayscalePortraits.Reset();
        }
        _status.SetActive(!available || count == 0);
        _grid.SetActive(available && count > 0);
        _statusText.text = available ? (_entries!.Count == 0 ? "NO V BLOODS AVAILABLE" : "NO V BLOODS MATCH THIS FILTER") :
            _syncEnabled && _syncStatus != null
                ? _syncStatus
                : _serverConnected
                ? "SERVER CONNECTED\n\nSummons synchronization is unavailable. Combat summoning is unavailable."
                : "SERVER STATUS UNKNOWN\n\nCheck that Blood Ascendant is installed on the server.";
        int pageCount = Math.Max(1, (count + PageSize - 1) / PageSize);
        _pageLabel.text = available
            ? $"PAGE {_page + 1} / {pageCount}   |   {count} SHOWN   |   {Browse.CapturedCount} / {_entries!.Count} CAPTURED"
            : "";
        _notice.text = _familiarWarning ?? (_syncEnabled && !_actionsEnabled ? "ACTIONS UNAVAILABLE" :
            _actionsEnabled && CollectionSync.Availability.Advertised ? "SUMMON AVAILABILITY IS NOT LIVE FAMILIAR STATUS" : "");
        _previous.interactable = available && !CollectionSync.IsPending && _page > 0;
        _next.interactable = available && !CollectionSync.IsPending && _page + 1 < pageCount;
        _refresh.interactable = CollectionSync.CanRequest;
        foreach (var filter in FilterButtons)
        {
            filter.Value.interactable = available && !CollectionSync.IsPending;
            filter.Value.GetComponent<Image>().color = filter.Key == _filter
                ? AscendantTheme.Active
                : Surface;
        }
        _sortButton.interactable = available && !CollectionSync.IsPending;
        _sortLabel.text = _sort switch
        {
            CollectionSort.Catalog => "ORDER: CATALOG",
            CollectionSort.CapturedFirst => "ORDER: CAPTURED FIRST",
            _ => "ORDER: FAVORITES FIRST"
        };

        for (int index = 0; index < Cards.Count; index++)
        {
            Card card = Cards[index];
            int entryIndex = _page * PageSize + index;
            bool visible = _visibleEntries != null && entryIndex < count;
            card.Root.SetActive(visible);
            RenderedIds[index] = visible ? _visibleEntries![entryIndex].PrefabId : 0;
            if (!visible)
            {
                continue;
            }

            FamiliarCollectionEntry entry = _visibleEntries![entryIndex];
            card.Frame.color = Browse.InspectedPrefabId == entry.PrefabId ? Gold : Border;
            card.Background.color = entry.Captured ? AscendantTheme.CapturedCard : AscendantTheme.LockedCard;
            card.Inspect.interactable = entry.Captured && !CollectionSync.IsPending;
            card.Favorite.interactable = _actionsEnabled && !CollectionSync.IsPending;
            card.FavoriteIcon.color = entry.Favorite ? Gold : Muted;
            card.Name.text = entry.Name;
            card.Name.color = entry.Captured ? Parchment : Muted;
            card.State.color = entry.Captured ? Parchment : Muted;
            card.State.text = entry.Captured
                ? (entry.Selected ? "PREFERRED" : entry.Progress is FamiliarProgressView progress
                    ? $"LEVEL {progress.Level}" : "CAPTURED") + (entry.Favorite ? "  |  FAVORITE" : "")
                : "NOT CAPTURED" + (entry.Favorite ? "  |  FAVORITE" : "");
        }
        FamiliarCollectionEntry? inspected = Browse.Inspected;
        _details.SetActive(inspected is not null);
        if (inspected is not null)
        {
            _detailName.text = inspected.Name;
            _detailState.text = inspected.Captured
                ? "CAPTURED" + (inspected.Selected ? "  |  PREFERRED" : "") + (inspected.Favorite ? "\nFAVORITE" : "")
                : "NOT CAPTURED";
            float ratio = 0;
            if (inspected.Captured && inspected.Progress is FamiliarProgressView progress)
            {
                bool max = progress.Level == 90;
                _detailProgress.text = max ? $"FAMILIAR LEVEL {progress.Level}\nMAXIMUM LEVEL"
                    : $"FAMILIAR LEVEL {progress.Level}\n{progress.Experience:N0} / {progress.RequiredExperience:N0} XP";
                ratio = max ? 1 : progress.RequiredExperience > 0
                    ? Mathf.Clamp01((float)((double)progress.Experience / progress.RequiredExperience)) : 0;
            }
            else _detailProgress.text = inspected.Captured ? "FAMILIAR PROGRESS\nUNAVAILABLE" : "FAMILIAR PROGRESS\nLOCKED";
            SetAnchors(_progressFill.gameObject, 0, 0, ratio, 1);
            _detailHint.text = !inspected.Captured
                ? "Capture this V Blood to unlock familiar actions."
                : !_actionsEnabled ? "Familiar actions are currently unavailable."
                : "Preferred is a saved selection, not an active summon.";
            _preferLabel.text = inspected.Selected ? "CLEAR PREFERENCE" : "SET PREFERRED";
            _prefer.gameObject.SetActive(_actionsEnabled && inspected.Captured);
            _summon.gameObject.SetActive(_actionsEnabled && inspected.Captured && CollectionSync.Availability.CanSummon(inspected));
            _dismiss.gameObject.SetActive(_actionsEnabled && inspected.Captured && CollectionSync.Availability.CanDismiss);
            _prefer.interactable = _actionsEnabled && inspected.Captured && !CollectionSync.IsPending;
            _summon.interactable = _actionsEnabled && CollectionSync.Availability.CanSummon(inspected) &&
                CollectionSync.CooldownSeconds == 0 && !CollectionSync.IsPending;
            _dismiss.interactable = _actionsEnabled && CollectionSync.Availability.CanDismiss && !CollectionSync.IsPending;
        }
        _lastVisualFrame = -1;
    }

    internal static void UpdateVisuals()
    {
        if (_panel == null || !_panel.activeInHierarchy || _visibleEntries is null || _lastVisualFrame == Time.frameCount) return;
        _lastVisualFrame = Time.frameCount;
        bool createdThisFrame = false;
        for (int index = 0; index < Cards.Count; index++)
        {
            int entryIndex = _page * PageSize + index;
            if (entryIndex >= _visibleEntries.Count) continue;
            FamiliarCollectionEntry entry = _visibleEntries[entryIndex];
            Card card = Cards[index];
            (string name, Sprite? portrait, PortraitStatus status) = CollectionVisuals.Resolve(entry.PrefabId);
            if (!entry.Captured && portrait != null)
                portrait = GrayscalePortraits.Get(entry.PrefabId, portrait, ref createdThisFrame);
            card.Name.text = name;
            card.Portrait.sprite = portrait;
            SetPortraitFraming(card.Portrait, entry.PrefabId);
            card.Portrait.color = portrait == null ? AscendantTheme.Raised
                : Color.white;
            card.LockedOverlay.SetActive(!entry.Captured && portrait != null);
            card.MissingPortrait.gameObject.SetActive(portrait == null);
            card.MissingPortrait.text = PortraitText.Label(status, portrait != null);
            if (Browse.InspectedPrefabId == entry.PrefabId && _detailPortrait != null &&
                _detailMissing != null && _detailName != null)
            {
                _detailName.text = name;
                _detailPortrait.sprite = portrait;
                SetPortraitFraming(_detailPortrait, entry.PrefabId);
                _detailPortrait.color = portrait == null ? Surface : Color.white;
                _detailMissing.gameObject.SetActive(portrait == null);
                _detailMissing.text = PortraitText.Label(status, portrait != null);
            }
        }
    }

    private static void PreviousPage()
    {
        if (Browse.PreviousPage()) Refresh();
    }

    private static void SetPortraitFraming(Image image, int prefabId)
    {
        // Dracula's portrait has substantial empty space around its full-body artwork.
        float inset = prefabId == -327335305 ? -0.4f : 0;
        SetAnchors(image.gameObject, inset, inset, 1 - inset, 1 - inset);
    }

    private static void InspectEntry(int slot)
    {
        if (!CollectionSync.IsPending && Browse.Inspect(slot)) Refresh();
    }

    private static void PreferInspected()
    {
        if (!_actionsEnabled || CollectionSync.IsPending || Browse.Inspected is not FamiliarCollectionEntry entry) return;
        if (entry.Captured) CollectionSync.Select(entry.Selected ? null : entry.PrefabId);
    }

    private static void FavoriteEntry(int index)
    {
        if (!_actionsEnabled || CollectionSync.IsPending || Browse.At(index) is not FamiliarCollectionEntry entry) return;
        CollectionSync.Favorite(entry.PrefabId, !entry.Favorite);
    }

    private static void SummonInspected()
    {
        if (!_actionsEnabled || CollectionSync.IsPending || Browse.Inspected is not FamiliarCollectionEntry entry ||
            !CollectionSync.Availability.CanSummon(entry)) return;
        _familiarWarning = null;
        CollectionSync.Summon(entry.PrefabId);
    }

    private static void DismissFamiliar()
    {
        if (!_actionsEnabled || CollectionSync.IsPending || !CollectionSync.Availability.CanDismiss) return;
        _familiarWarning = null;
        CollectionSync.Dismiss();
    }

    private static void NextPage()
    {
        if (Browse.NextPage()) Refresh();
    }

    private static void SelectFilter(CollectionFilter filter)
    {
        if (!CollectionSync.IsPending && Browse.SelectFilter(filter)) Refresh();
    }

    private static void NextSort()
    {
        if (!CollectionSync.IsPending && Browse.NextSort()) Refresh();
    }


    private static void RefreshSnapshot() => CollectionSync.Request(true);

    internal static void Show()
    {
        if (_panel != null && !_panel.activeSelf)
        {
            _panel.SetActive(true);
            CollectionSync.Request();
        }
    }

    internal static void Hide()
    {
        if (_panel != null && _panel.activeSelf)
        {
            _panel.SetActive(false);
            foreach (Card card in Cards) card.Portrait.sprite = null;
            if (_detailPortrait != null) _detailPortrait.sprite = null;
            GrayscalePortraits.Reset();
        }
    }

    private static GameObject CreateElement(string name, Transform parent)
    {
        GameObject element = new(name);
        element.layer = _layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static TextMeshProUGUI AddText(
        Transform parent, string name, string text, float size, TextAlignmentOptions alignment)
    {
        GameObject element = CreateElement(name, parent);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.raycastTarget = false;
        SetAnchors(element, 0, 0, 1, 1);
        return label;
    }

    private static void SetAnchors(GameObject element, float left, float bottom, float right, float top)
    {
        RectTransform rect = element.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
