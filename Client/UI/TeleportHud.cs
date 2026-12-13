using BloodAscendant.Shared;
using ProjectM.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class TeleportHud
{
    private sealed record Shortcut(GameObject Root, Button Button, TextMeshProUGUI Label);
    private static readonly Dictionary<string, Shortcut> Shortcuts = new();
    private static GameObject? _root;
    private static RectTransform? _content, _cooldownFill;
    private static Image? _cooldownImage;
    private static TextMeshProUGUI? _status;
    private static int _cooldownSpan;
    private static TeleportSnapshot? _snapshot;
    private static ClockHUDParent? _clock;
    private static float _nextSearch, _nextPosition;
    private static bool _warned, _placed;
    private static float _bottom;
    internal static float? BottomScreen => _placed && _root != null && _root.activeInHierarchy ? _bottom : null;

    internal static void Create(Transform parent)
    {
        _root = TeleportSettingsPanel.Element("BloodAscendant_TeleportHUD", parent, 1, 1, 1, 1);
        RectTransform root = _root.GetComponent<RectTransform>();
        root.pivot = new(1, 1);
        root.localScale = Vector3.one * TeleportHudLayout.CompactScale;
        Image background = _root.AddComponent<Image>(); background.color = AscendantTheme.HudBackground;
        AscendantArt.Button(background);
        TextMeshProUGUI title = TeleportSettingsPanel.Label(_root.transform, "Title", "TELEPORTS", 14, 0, 1, 1, 1);
        title.rectTransform.pivot = new(0.5f, 1);
        title.rectTransform.sizeDelta = new(-2 * TeleportHudLayout.Padding, TeleportHudLayout.HeaderHeight);
        title.rectTransform.anchoredPosition = new(0, -TeleportHudLayout.Padding);
        title.alignment = TextAlignmentOptions.Center;
        title.color = AscendantTheme.Gold;
        GameObject viewport = TeleportSettingsPanel.Element("Viewport", _root.transform, 0, 0, 1, 1);
        RectTransform view = viewport.GetComponent<RectTransform>();
        view.offsetMin = new(TeleportHudLayout.Padding, TeleportHudLayout.Padding + TeleportHudLayout.FooterHeight);
        view.offsetMax = new(-TeleportHudLayout.Padding, -TeleportHudLayout.Padding - TeleportHudLayout.HeaderHeight);
        viewport.AddComponent<RectMask2D>();
        GameObject content = TeleportSettingsPanel.Element("Places", viewport.transform, 0, 1, 1, 1);
        _content = content.GetComponent<RectTransform>(); _content.pivot = new(0.5f, 1);
        ScrollRect scroll = _root.AddComponent<ScrollRect>();
        scroll.viewport = view; scroll.content = _content;
        scroll.horizontal = false; scroll.vertical = true; scroll.inertia = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = TeleportHudLayout.RowHeight + TeleportHudLayout.RowGap;
        GameObject footer = TeleportSettingsPanel.Element("Cooldown", _root.transform, 0, 0, 1, 0);
        RectTransform footerRect = footer.GetComponent<RectTransform>();
        footerRect.pivot = new(0.5f, 0);
        footerRect.sizeDelta = new(-2 * TeleportHudLayout.Padding, TeleportHudLayout.FooterHeight);
        footerRect.anchoredPosition = new(0, TeleportHudLayout.Padding);
        Image footerBackground = footer.AddComponent<Image>();
        footerBackground.color = AscendantTheme.Raised;
        footerBackground.raycastTarget = false;
        _status = TeleportSettingsPanel.Label(footer.transform, "Status", "", 13, 0.04f, 0.32f, 0.96f, 0.96f);
        _status.alignment = TextAlignmentOptions.Center;
        _status.fontSizeMin = 11;
        _status.enableWordWrapping = false;
        GameObject track = TeleportSettingsPanel.Element("Track", footer.transform, 0.05f, 0.14f, 0.95f, 0.24f);
        Image trackImage = track.AddComponent<Image>();
        trackImage.color = AscendantTheme.Ink;
        trackImage.raycastTarget = false;
        GameObject fill = TeleportSettingsPanel.Element("Fill", track.transform, 0, 0, 1, 1);
        _cooldownImage = fill.AddComponent<Image>();
        _cooldownImage.raycastTarget = false;
        _cooldownFill = fill.GetComponent<RectTransform>();
        _root.SetActive(false);
    }

    internal static void Update(bool eligible)
    {
        if (_root == null || _content == null || _status == null ||
            _cooldownFill == null || _cooldownImage == null) return;
        if (!ReferenceEquals(_snapshot, TeleportSync.Snapshot)) Rebuild();
        if (!eligible || Shortcuts.Count == 0) { _root.SetActive(false); return; }
        if (Time.realtimeSinceStartup >= _nextPosition)
        {
            _nextPosition = Time.realtimeSinceStartup + 0.25f;
            Position();
        }
        _root.SetActive(_placed);
        int cooldown = TeleportSync.Cooldown;
        bool ready = TeleportSync.CanTravel;
        foreach (Shortcut shortcut in Shortcuts.Values)
        {
            shortcut.Button.interactable = ready;
            shortcut.Label.color = ready ? AscendantTheme.Text : AscendantTheme.Muted;
        }
        _status.text = TeleportHudLayout.StatusText(cooldown, TeleportSync.IsPending, TeleportSync.HasError, ready);
        Color error = Color.Lerp(AscendantTheme.Blood, AscendantTheme.Text, 0.45f);
        _status.color = cooldown > 0 ? AscendantTheme.Gold : TeleportSync.HasError ? error : AscendantTheme.Text;
        _cooldownSpan = cooldown == 0 ? 0 : Math.Max(_cooldownSpan, cooldown);
        float fraction = cooldown > 0 ? (float)cooldown / _cooldownSpan : ready && !TeleportSync.HasError ? 1 : 0;
        _cooldownFill.anchorMax = new(fraction, 1);
        _cooldownImage.color = cooldown > 0 ? AscendantTheme.Gold : AscendantTheme.Progress;
    }

    private static void Rebuild()
    {
        _snapshot = TeleportSync.Snapshot;
        TeleportItem[] visible = _snapshot?.Items.Where(place => place.Visible).ToArray() ?? Array.Empty<TeleportItem>();
        foreach (string id in Shortcuts.Keys.Except(visible.Select(place => place.Id)).ToArray())
        { UnityEngine.Object.Destroy(Shortcuts[id].Root); Shortcuts.Remove(id); }
        for (int i = 0; i < visible.Length; i++)
        {
            TeleportItem place = visible[i];
            if (!Shortcuts.TryGetValue(place.Id, out Shortcut? shortcut))
            {
                Button button = TeleportSettingsPanel.Button(_content!, "Place_" + place.Id, 0, 1, 1, 1,
                    () => TeleportSync.Request(new(TeleportActionKind.Travel, place.Id)), out var label);
                label.richText = false;
                label.fontSize = label.fontSizeMax = 15;
                label.fontSizeMin = 13;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.rectTransform.offsetMin = new(8, 0);
                label.rectTransform.offsetMax = new(-8, 0);
                AscendantMenu.ApplyTypography(button.transform);
                shortcut = new(button.gameObject, button, label);
                Shortcuts.Add(place.Id, shortcut);
            }
            RectTransform rect = shortcut.Root.GetComponent<RectTransform>();
            rect.pivot = new(0.5f, 1);
            rect.anchoredPosition = new(0, -i * (TeleportHudLayout.RowHeight + TeleportHudLayout.RowGap));
            rect.sizeDelta = new(0, TeleportHudLayout.RowHeight);
            shortcut.Label.text = place.Name;
        }
        _content!.sizeDelta = new(0, TeleportHudLayout.ContentHeight(visible.Length));
        _nextPosition = 0;
    }

    private static void Position()
    {
        _placed = false;
        try
        {
            if (_clock == null && Time.realtimeSinceStartup >= _nextSearch)
            {
                _nextSearch = Time.realtimeSinceStartup + 5;
                _clock = UnityEngine.Object.FindObjectOfType<ClockHUDParent>();
            }
            Image? artwork = _clock != null ? _clock.Numbers_Day : null;
            if (artwork == null || !artwork.gameObject.activeInHierarchy)
                artwork = _clock != null ? _clock.Numbers_Night : null;
            RectTransform? rect = artwork != null ? artwork.rectTransform : null;
            Canvas? overlay = _root!.GetComponentInParent<Canvas>();
            Canvas? native = rect != null ? rect.GetComponentInParent<Canvas>() : null;
            if (rect != null && rect.gameObject.activeInHierarchy && rect.rect.width > 0 && rect.rect.height > 0 &&
                native != null && overlay != null)
            {
                Camera? camera = native.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : native.rootCanvas.worldCamera;
                Rect bounds = rect.rect;
                float centerX = (bounds.xMin + bounds.xMax) / 2;
                float centerY = (bounds.yMin + bounds.yMax) / 2;
                Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(centerX, centerY, 0)));
                Vector2 horizontal = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(bounds.xMax, centerY, 0)));
                Vector2 vertical = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(new Vector3(centerX, bounds.yMax, 0)));
                if (TeleportHudLayout.TryClockBounds((center.x, center.y), (horizontal.x, horizontal.y), (vertical.x, vertical.y),
                    out float left, out float bottom, out float top) &&
                    TeleportHudLayout.TryPlace(Screen.width, Screen.height, overlay.scaleFactor, left, bottom, top,
                    Shortcuts.Count, out float x, out float y, out float height))
                {
                    RectTransform root = _root.GetComponent<RectTransform>();
                    root.anchoredPosition = new(x, y); root.sizeDelta = new(TeleportHudLayout.Width, height);
                    _bottom = Screen.height + (y - height * TeleportHudLayout.CompactScale) * overlay.scaleFactor;
                    _placed = true; _warned = false;
                    return;
                }
            }
            if (!_warned) Plugin.Instance.Log.LogWarning("Teleport shortcuts are waiting for valid visible day/night clock artwork.");
            _warned = true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NullReferenceException or Il2CppInterop.Runtime.Il2CppException)
        {
            _clock = null;
            if (!_warned) Plugin.Instance.Log.LogWarning($"Teleport day/night clock placement unavailable: {exception}");
            _warned = true;
        }
    }

    internal static void Reset()
    {
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = null; _content = _cooldownFill = null; _cooldownImage = null;
        _status = null; _snapshot = null; _clock = null; _cooldownSpan = 0;
        Shortcuts.Clear(); _nextPosition = _nextSearch = 0; _warned = _placed = false;
    }
}
