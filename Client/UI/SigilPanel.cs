using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class SigilPanel
{
    private static readonly List<SigilCard> Cards = new();
    private static GameObject? _panel;
    private static GameObject? _empty;
    private static TextMeshProUGUI? _emptyText;
    private static GameObject? _inventory;
    private static TextMeshProUGUI? _summary;
    private static TextMeshProUGUI? _notice;
    private static TextMeshProUGUI? _slotText;
    private static Button? _clearSlot;
    private static TextMeshProUGUI? _pageText;
    private static Button? _previousPage;
    private static Button? _nextPage;
    private static Button? _refresh;
    private static SigilSnapshotView? _snapshot;
    private static string _message = "SIGILS UNAVAILABLE\n\nNo enabled sigil announcement received from the server.";
    private static bool _pending;
    private static string _pendingMessage = "";
    private static int _page;

    private sealed record SigilCard(GameObject Root, TextMeshProUGUI Name, TextMeshProUGUI State,
        Button Equip, TextMeshProUGUI EquipLabel, Button Upgrade, TextMeshProUGUI UpgradeLabel);

    internal static bool IsVisible => _panel != null && _panel.activeInHierarchy;
    internal static int Page => _page;

    internal static void Create(Transform parent)
    {
        _panel = Element("BloodAscendant_Sigils", parent);
        Image panel = _panel.AddComponent<Image>();
        panel.color = AscendantTheme.Ink;
        AscendantArt.Button(panel);
        Anchors(_panel, 0.75f, 0.03f, 0.99f, 0.98f);
        _empty = Element("Status", _panel.transform);
        _empty.AddComponent<Image>().color = AscendantTheme.Surface;
        Anchors(_empty, 0.04f, 0.08f, 0.96f, 0.94f);
        _emptyText = Text(_empty.transform, "Message", "", 17);

        _inventory = Element("Inventory", _panel.transform);
        _inventory.AddComponent<RectTransform>();
        Anchors(_inventory, 0.02f, 0.03f, 0.98f, 0.98f);
        _summary = Text(_inventory.transform, "Summary", "", 14);
        Anchors(_summary.gameObject, 0.02f, 0.92f, 0.98f, 0.99f);
        _notice = Text(_inventory.transform, "Notice", "", 11);
        Anchors(_notice.gameObject, 0.02f, 0.84f, 0.98f, 0.91f);

        GameObject slots = Element("Slots", _inventory.transform);
        slots.AddComponent<RectTransform>();
        Anchors(slots, 0, 0.72f, 1, 0.83f);
        _slotText = Text(slots.transform, "SelectedSlot", "", 12);
        Anchors(_slotText.gameObject, 0.02f, 0, 0.73f, 1);
        _clearSlot = AddButton(slots.transform, "ClearSlot", "UNEQUIP", 0.75f, 0.98f, ClearSlot, out _);

        GameObject grid = Element("SigilGrid", _inventory.transform);
        grid.AddComponent<RectTransform>();
        Anchors(grid, 0.01f, 0.13f, 0.99f, 0.71f);
        for (int i = 0; i < SigilProtocol.PageSize; i++) Cards.Add(CreateCard(grid.transform, i));
        GameObject navigation = Element("Navigation", _inventory.transform);
        navigation.AddComponent<RectTransform>();
        Anchors(navigation, 0, 0, 1, 0.1f);
        _previousPage = AddButton(navigation.transform, "PreviousPage", "PREV", 0.04f, 0.26f, PreviousPage, out _);
        _nextPage = AddButton(navigation.transform, "NextPage", "NEXT", 0.74f, 0.96f, NextPage, out _);
        _pageText = Text(navigation.transform, "Page", "", 12);
        Anchors(_pageText.gameObject, 0.27f, 0, 0.73f, 1);
        _refresh = AddButton(_panel.transform, "Refresh", "REFRESH", 0.77f, 0.97f,
            () => SigilSync.Request(_page), out _);
        Anchors(_refresh.gameObject, 0.77f, 0.91f, 0.97f, 0.99f);
        Anchors(_summary.gameObject, 0.02f, 0.92f, 0.76f, 0.99f);
        Render();
        _panel.SetActive(false);
    }

    internal static void Show()
    {
        if (_panel == null || _panel.activeSelf) return;
        _panel.SetActive(true);
        SigilSync.Request(_page);
    }

    internal static void Hide()
    {
        if (_panel != null) _panel.SetActive(false);
    }

    internal static void Available()
    {
        if (!_pending && _snapshot is null)
            _message = "SIGILS READY\n\nOpen this tab to request the inventory.";
        Render();
    }

    internal static void RefreshAvailability() => Render();

    internal static void Pending(bool action)
    {
        _pending = true;
        _pendingMessage = action ? "UPDATING SIGILS... SERVER VALIDATION PENDING" : "LOADING SIGILS...";
        Render();
    }

    internal static void Unavailable(string message, bool resetPage = false)
    {
        _pending = false;
        _snapshot = null;
        BoardPanel.GlyphUnavailable();
        ProgressionPanel.SetGlyphBonuses(null);
        if (resetPage) _page = 0;
        _message = message;
        Render();
    }

    internal static void SetSnapshot(SigilSnapshotView snapshot)
    {
        if (snapshot.Equipped.Count != 1)
            throw new InvalidDataException("The board requires exactly one glyph socket.");
        _pending = false;
        _snapshot = snapshot;
        _page = snapshot.Page;
        BoardPanel.SetGlyph(snapshot);
        ProgressionPanel.SetGlyphBonuses(snapshot.Bonuses, snapshot.EffectsApplied);
        Render();
    }

    internal static void Reset()
    {
        DestroyView();
        _snapshot = null;
        _message = "SIGILS UNAVAILABLE\n\nNo enabled sigil announcement received from the server.";
        ProgressionPanel.SetGlyphBonuses(null);
        _pending = false;
        _pendingMessage = "";
        _page = 0;
    }

    internal static void DestroyView()
    {
        if (_panel != null) UnityEngine.Object.Destroy(_panel);
        _panel = null;
        _empty = null;
        _emptyText = null;
        _inventory = null;
        _summary = null;
        _notice = null;
        _slotText = null;
        _clearSlot = null;
        _pageText = null;
        _previousPage = null;
        _nextPage = null;
        _refresh = null;
        Cards.Clear();
    }

    private static void Render()
    {
        if (_empty == null || _emptyText == null || _inventory == null || _summary == null ||
            _notice == null || _slotText == null ||
            _clearSlot == null || _pageText == null || _previousPage == null || _nextPage == null ||
            _refresh == null) return;
        _refresh.interactable = !_pending && SigilSync.CanRequest;
        SigilSnapshotView? snapshot = _snapshot;
        _empty.SetActive(snapshot is null);
        _inventory.SetActive(snapshot is not null);
        _emptyText.text = _pending ? _pendingMessage : _message;
        if (snapshot is null) return;

        _summary.text = $"GLYPHS  |  {snapshot.UpgradePoints:N0} UPGRADE POINTS";
        string effects = snapshot.EffectsApplied
            ? "SERVER REPORTS SIGIL EFFECTS ACTIVE"
            : "SIGIL GAMEPLAY EFFECTS NOT APPLIED";
        _notice.text = effects + (_pending ? $"  |  {_pendingMessage}" : "  |  SERVER VALIDATES ACTIONS");
        int? equipped = snapshot.Equipped[0];
        _slotText.text = "BOARD GLYPH  |  " +
            (equipped.HasValue ? $"SIGIL #{equipped.Value}" : "EMPTY");
        _clearSlot.interactable = !_pending && equipped.HasValue;
        _pageText.text = $"{snapshot.Page + 1} / {snapshot.PageCount}  |  {snapshot.TotalSigils} SIGILS";
        _previousPage.interactable = !_pending && snapshot.Page > 0;
        _nextPage.interactable = !_pending && snapshot.Page + 1 < snapshot.PageCount;
        for (int index = 0; index < Cards.Count; index++)
        {
            SigilCard card = Cards[index];
            bool visible = index < snapshot.Items.Count;
            card.Root.SetActive(visible);
            if (!visible) continue;
            SigilItemView item = snapshot.Items[index];
            int rows = Math.Max(4, snapshot.Items.Count);
            Anchors(card.Root, 0.01f, 1f - (index + 1) / (float)rows + 0.006f,
                0.99f, 1f - index / (float)rows - 0.006f);
            SigilListPresentation presentation = SigilListPresentation.For(snapshot, item, _pending);
            card.Root.GetComponent<Image>().color = presentation.Locked ? AscendantTheme.Surface : AscendantTheme.Raised;
            card.Name.color = presentation.Locked ? AscendantTheme.Muted : AscendantTheme.Text;
            card.State.color = presentation.Locked ? AscendantTheme.Muted : AscendantTheme.Text;
            card.Name.text = $"{item.Name}  #{item.Id}";
            card.State.text = presentation.State;
            card.EquipLabel.text = presentation.Equip.Label;
            card.Equip.interactable = presentation.CanEquip;
            card.UpgradeLabel.text = presentation.UpgradeLabel;
            card.Upgrade.interactable = presentation.CanUpgrade;
        }
    }

    private static SigilCard CreateCard(Transform parent, int index)
    {
        GameObject root = Element($"Sigil{index}", parent);
        Image background = root.AddComponent<Image>();
        background.color = AscendantTheme.Raised;
        AscendantArt.Button(background);
        Anchors(root, 0.01f, 0, 0.99f, 1);
        TextMeshProUGUI name = Text(root.transform, "Name", "", 14);
        name.alignment = TextAlignmentOptions.Left;
        Anchors(name.gameObject, 0.03f, 0.52f, 0.56f, 0.96f);
        TextMeshProUGUI state = Text(root.transform, "State", "", 11);
        state.alignment = TextAlignmentOptions.Right;
        Anchors(state.gameObject, 0.57f, 0.52f, 0.97f, 0.96f);
        Button equip = AddButton(root.transform, "Equip", "", 0.03f, 0.49f,
            () => Equip(index), out TextMeshProUGUI equipLabel);
        Anchors(equip.gameObject, 0.03f, 0.05f, 0.49f, 0.47f);
        Button upgrade = AddButton(root.transform, "Upgrade", "", 0.51f, 0.97f,
            () => Upgrade(index), out TextMeshProUGUI upgradeLabel);
        Anchors(upgrade.gameObject, 0.51f, 0.05f, 0.97f, 0.47f);
        return new SigilCard(root, name, state, equip, equipLabel, upgrade, upgradeLabel);
    }

    private static void Equip(int index)
    {
        if (_pending || _snapshot is null || index >= _snapshot.Items.Count) return;
        SigilItemView item = _snapshot.Items[index];
        SigilEquipChoice choice = SigilEquipChoice.For(_snapshot, item, 0);
        if (choice.Enabled) SigilSync.Equip(choice.Slot, choice.SigilId, _snapshot.Page);
    }

    private static void Upgrade(int index)
    {
        if (_pending || _snapshot is null || index >= _snapshot.Items.Count) return;
        SigilItemView item = _snapshot.Items[index];
        if (item.Rank > 0 && item.CanUpgrade) SigilSync.Upgrade(item.Id, _snapshot.Page);
    }

    private static void ClearSlot()
    {
        if (!_pending && _snapshot is not null && _snapshot.Equipped[0].HasValue)
            SigilSync.Equip(0, null, _snapshot.Page);
    }

    private static void PreviousPage()
    {
        if (!_pending && _snapshot is not null && _snapshot.Page > 0) SigilSync.Request(_snapshot.Page - 1);
    }

    private static void NextPage()
    {
        if (!_pending && _snapshot is not null && _snapshot.Page + 1 < _snapshot.PageCount)
            SigilSync.Request(_snapshot.Page + 1);
    }

    private static GameObject Element(string name, Transform parent)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static Button AddButton(Transform parent, string name, string text, float left, float right,
        Action click, out TextMeshProUGUI label)
    {
        GameObject root = Element(name, parent);
        Image background = root.AddComponent<Image>();
        background.color = AscendantTheme.Button;
        AscendantArt.Button(background);
        Anchors(root, left, 0, right, 1);
        label = Text(root.transform, "Label", text, 11);
        Button button = root.AddComponent<Button>();
        button.onClick.AddListener((UnityAction)(() => click()));
        return button;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string value, float size)
    {
        GameObject element = Element(name, parent);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 8;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = AscendantTheme.Text;
        label.raycastTarget = false;
        label.richText = false;
        Anchors(element, 0, 0, 1, 1);
        return label;
    }

    private static void Anchors(GameObject element, float left, float bottom, float right, float top)
    {
        RectTransform rect = element.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
