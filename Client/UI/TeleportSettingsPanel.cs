using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class TeleportSettingsPanel
{
    private const int PageSize = 4;
    private sealed record Row(GameObject Root, TextMeshProUGUI Name, Button Toggle, TextMeshProUGUI ToggleText,
        Button Delete, TextMeshProUGUI DeleteText);
    private static readonly List<Row> Rows = new();
    private static GameObject? _root;
    private static TMP_InputField? _name;
    private static TextMeshProUGUI? _limit, _status, _pageLabel, _empty, _saveHint;
    private static Button? _save, _refresh, _previous, _next;
    private static int _page;
    private static string? _deleteId;
    private static long _confirmUntil;

    internal static void Create(Transform parent)
    {
        _root = Element("TeleportSettings", parent, 0.04f, 0.025f, 0.96f, 0.66f);
        Label(_root.transform, "Title", "TELEPORT SETTINGS", 22, 0, 0.89f, 0.78f, 1);
        TextMeshProUGUI subtitle = Label(_root.transform, "Subtitle",
            "Your places, always within reach.", 14, 0, 0.80f, 0.78f, 0.88f);
        subtitle.color = AscendantTheme.Muted;
        GameObject list = Card("ShowTeleports", _root.transform, 0, 0.10f, 0.61f, 0.78f);
        GameObject saveCard = Card("SaveTeleports", _root.transform, 0.63f, 0.10f, 1, 0.78f);
        Label(list.transform, "Title", "Show Teleports", 19, 0.035f, 0.87f, 0.96f, 0.98f);
        TextMeshProUGUI listHint = Label(list.transform, "Description",
            "Choose which places appear beside the minimap.", 14, 0.035f, 0.78f, 0.96f, 0.87f);
        listHint.color = AscendantTheme.Muted;
        Label(saveCard.transform, "Title", "Save Teleports", 19, 0.06f, 0.87f, 0.69f, 0.98f);
        for (int i = 0; i < PageSize; i++)
        {
            int row = i;
            float top = 0.76f - i * 0.15f;
            GameObject root = Element("Place" + i, list.transform, 0.025f, top - 0.135f, 0.975f, top);
            Image background = root.AddComponent<Image>();
            AscendantArt.Surface(background);
            background.color = i % 2 == 0 ? AscendantTheme.Raised : AscendantTheme.Surface;
            TextMeshProUGUI name = Label(root.transform, "Name", "", 17, 0.025f, 0, 0.61f, 1);
            name.richText = false;
            name.enableWordWrapping = false;
            name.overflowMode = TextOverflowModes.Ellipsis;
            Button toggle = Button(root.transform, "Visible", 0.63f, 0.04f, 0.77f, 0.96f, () => Toggle(row), out var toggleText);
            Button delete = Button(root.transform, "Delete", 0.79f, 0.04f, 0.985f, 0.96f, () => Delete(row), out var deleteText);
            StyleControl(toggle, toggleText);
            StyleControl(delete, deleteText);
            Rows.Add(new(root, name, toggle, toggleText, delete, deleteText));
        }
        _empty = Label(list.transform, "Empty", "", 17, 0.06f, 0.28f, 0.94f, 0.68f);
        _empty.alignment = TextAlignmentOptions.Center;
        _empty.color = AscendantTheme.Muted;
        _previous = Button(list.transform, "Previous", 0.035f, 0.025f, 0.23f, 0.13f,
            () => { _page--; _deleteId = null; }, out var previous);
        previous.text = "Previous";
        StyleControl(_previous, previous);
        _next = Button(list.transform, "Next", 0.77f, 0.025f, 0.965f, 0.13f,
            () => { _page++; _deleteId = null; }, out var next);
        next.text = "Next";
        StyleControl(_next, next);
        _pageLabel = Label(list.transform, "Page", "", 14, 0.25f, 0.025f, 0.75f, 0.13f);
        _pageLabel.alignment = TextAlignmentOptions.Center;
        _pageLabel.color = AscendantTheme.Muted;
        _limit = Label(saveCard.transform, "Limit", "-- / --", 18, 0.70f, 0.87f, 0.94f, 0.98f);
        _limit.alignment = TextAlignmentOptions.MidlineRight;
        _limit.color = AscendantTheme.Gold;
        TextMeshProUGUI allowance = Label(saveCard.transform, "Allowance",
            "Saved places / server allowance", 14, 0.06f, 0.78f, 0.94f, 0.87f);
        allowance.color = AscendantTheme.Muted;
        TextMeshProUGUI nameLabel = Label(saveCard.transform, "NameLabel", "PLACE NAME", 13, 0.06f, 0.64f, 0.94f, 0.73f);
        nameLabel.color = AscendantTheme.Muted;
        GameObject input = Element("NameInput", saveCard.transform, 0.06f, 0.46f, 0.94f, 0.63f);
        Image inputBackground = input.AddComponent<Image>();
        AscendantArt.Button(inputBackground);
        inputBackground.color = AscendantTheme.Raised;
        _name = input.AddComponent<TMP_InputField>();
        _name.targetGraphic = inputBackground;
        GameObject viewport = Element("Viewport", input.transform, 0.04f, 0.02f, 0.96f, 0.98f);
        viewport.AddComponent<RectMask2D>();
        TextMeshProUGUI text = Label(viewport.transform, "Text", "", 18, 0, 0, 1, 1);
        text.richText = false;
        _name.textViewport = viewport.GetComponent<RectTransform>();
        _name.textComponent = text;
        TextMeshProUGUI placeholder = Label(viewport.transform, "Placeholder", "e.g. Castle or Copper Mine", 16, 0, 0, 1, 1);
        placeholder.color = AscendantTheme.Muted;
        _name.placeholder = placeholder;
        _name.characterLimit = 32;
        _name.lineType = TMP_InputField.LineType.SingleLine;
        _name.text = "";
        _saveHint = Label(saveCard.transform, "Hint", "", 14, 0.06f, 0.28f, 0.94f, 0.44f);
        _save = Button(saveCard.transform, "Save", 0.06f, 0.07f, 0.94f, 0.24f, Save, out var save);
        save.text = "Save current place";
        StyleControl(_save, save, true);
        _refresh = Button(_root.transform, "Refresh", 0.84f, 0.875f, 1, 0.985f,
            () => TeleportSync.Request(new(TeleportActionKind.View)), out var refresh);
        refresh.text = "Refresh";
        StyleControl(_refresh, refresh);
        _status = Label(_root.transform, "Status", "", 14, 0.005f, 0, 0.995f, 0.085f);
    }

    internal static void Refresh()
    {
        if (_root == null || !_root.activeInHierarchy || _name == null || _limit == null || _status == null ||
            _pageLabel == null || _empty == null || _saveHint == null || _save == null || _refresh == null ||
            _previous == null || _next == null) return;
        TeleportSnapshot? snapshot = TeleportSync.Snapshot;
        int count = snapshot?.Items.Count ?? 0;
        int pages = Math.Max(1, (count + PageSize - 1) / PageSize);
        _page = Math.Clamp(_page, 0, pages - 1);
        if (Environment.TickCount64 >= _confirmUntil) _deleteId = null;
        for (int i = 0; i < Rows.Count; i++)
        {
            Row row = Rows[i];
            int index = _page * PageSize + i;
            bool exists = snapshot is not null && index < count;
            row.Root.SetActive(exists);
            if (!exists) continue;
            TeleportItem place = snapshot!.Items[index];
            row.Name.text = place.Name;
            row.ToggleText.text = place.Visible ? "ON" : "OFF";
            row.Toggle.image.color = place.Visible ? AscendantTheme.Active : AscendantTheme.Button;
            row.Toggle.interactable = TeleportSync.CanRequest;
            row.Delete.interactable = TeleportSync.CanRequest && !place.IsPublic;
            bool confirming = _deleteId == place.Id;
            row.DeleteText.text = place.IsPublic ? "PUBLIC" : confirming ? "Confirm" : "Delete";
            row.DeleteText.color = place.IsPublic ? AscendantTheme.Gold : confirming ? AscendantTheme.Text : AscendantTheme.Muted;
            row.Delete.image.color = confirming ? AscendantTheme.Active : AscendantTheme.Ink;
        }
        _empty.text = count == 0 ? snapshot is null ? "Waiting for saved places..." :
            "No saved places yet.\nName your first destination on the right." : "";
        _pageLabel.text = pages > 1 ? $"Page {_page + 1} of {pages}" :
            snapshot is null ? "" : $"{count} saved {(count == 1 ? "place" : "places")}";
        _previous.gameObject.SetActive(pages > 1);
        _next.gameObject.SetActive(pages > 1);
        _previous.interactable = _page > 0;
        _next.interactable = _page + 1 < pages;
        int personalCount = snapshot?.Items.Count(place => !place.IsPublic) ?? 0;
        _limit.text = snapshot is null ? "-- / --" : $"{personalCount} / {snapshot.Limit}";
        bool full = snapshot is not null && personalCount >= snapshot.Limit;
        _saveHint.text = snapshot is null ? "Connect to a compatible server to save places." :
            snapshot.Limit == 0 ? "Saving new places is disabled by this server." :
            full ? "All slots are used.\nDelete a saved place to free a slot." :
            "Saves your current position.\n1-32 letters/numbers, spaces, - _ '";
        _saveHint.color = full ? AscendantTheme.Gold : AscendantTheme.Muted;
        _save.interactable = TeleportSync.CanRequest && snapshot is not null && personalCount < snapshot.Limit &&
            TeleportProtocol.ValidName(_name.text.Trim());
        _refresh.interactable = TeleportSync.CanRequest;
        _status.text = _deleteId is not null ? "Select Confirm again to permanently delete that saved place." : TeleportSync.Status;
        _status.color = TeleportSync.HasError ? Color.Lerp(AscendantTheme.Blood, AscendantTheme.Text, 0.45f) :
            _deleteId is not null ? AscendantTheme.Gold : AscendantTheme.Muted;
    }

    private static TeleportItem? Item(int row) => TeleportSync.Snapshot?.Items.ElementAtOrDefault(_page * PageSize + row);
    private static void Toggle(int row)
    {
        TeleportItem? place = Item(row);
        if (place is not null) TeleportSync.Request(new(TeleportActionKind.Visibility, place.Id, Visible: !place.Visible));
    }
    private static void Delete(int row)
    {
        TeleportItem? place = Item(row);
        if (place is null || place.IsPublic) return;
        if (_deleteId != place.Id) { _deleteId = place.Id; _confirmUntil = Environment.TickCount64 + 10000; }
        else { _deleteId = null; TeleportSync.Request(new(TeleportActionKind.Delete, place.Id)); }
    }
    private static void Save()
    {
        if (_name != null) TeleportSync.Request(new(TeleportActionKind.Save, Name: _name.text.Trim()));
    }
    internal static void Reset()
    {
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null; _name = null; _limit = _status = _pageLabel = _empty = _saveHint = null;
        _save = _refresh = _previous = _next = null;
        Rows.Clear(); _page = 0; _deleteId = null; _confirmUntil = 0;
    }
    internal static GameObject Element(string name, Transform parent, float left, float bottom, float right, float top)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        RectTransform rect = element.AddComponent<RectTransform>();
        rect.anchorMin = new(left, bottom); rect.anchorMax = new(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return element;
    }
    internal static GameObject Card(string name, Transform parent, float left, float bottom, float right, float top)
    {
        GameObject card = Element(name, parent, left, bottom, right, top);
        Image background = card.AddComponent<Image>();
        AscendantArt.Surface(background);
        background.color = AscendantTheme.Ink;
        Image frame = Element("Frame", card.transform, 0, 0, 1, 1).AddComponent<Image>();
        AscendantArt.Frame(frame);
        frame.color = new Color(1, 1, 1, 0.45f);
        frame.raycastTarget = false;
        return card;
    }
    private static void StyleControl(Button button, TextMeshProUGUI label, bool primary = false)
    {
        label.fontSize = label.fontSizeMax = 16;
        label.fontSizeMin = 12;
        label.enableWordWrapping = false;
        button.image.color = primary ? AscendantTheme.Active : AscendantTheme.Button;
    }
    internal static TextMeshProUGUI Label(Transform parent, string name, string text, float size,
        float left, float bottom, float right, float top)
    {
        TextMeshProUGUI label = Element(name, parent, left, bottom, right, top).AddComponent<TextMeshProUGUI>();
        label.text = text; label.fontSize = size; label.enableAutoSizing = true;
        label.fontSizeMin = 10; label.fontSizeMax = size;
        label.color = AscendantTheme.Text; label.alignment = TextAlignmentOptions.MidlineLeft; label.raycastTarget = false;
        return label;
    }
    internal static Button Button(Transform parent, string name, float left, float bottom, float right, float top,
        Action click, out TextMeshProUGUI label)
    {
        GameObject root = Element(name, parent, left, bottom, right, top);
        Image image = root.AddComponent<Image>(); image.color = AscendantTheme.Button; AscendantArt.Button(image);
        Button button = root.AddComponent<Button>(); button.targetGraphic = image;
        button.onClick.AddListener((UnityAction)click);
        label = Label(root.transform, "Label", "", 12, 0.02f, 0, 0.98f, 1);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }
}
