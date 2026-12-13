using BloodAscendant.Client.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class SettingsPanel
{
    private static GameObject? _panel;
    private static Toggle? _toggle;
    private static Image? _track;
    private static RectTransform? _knob;
    private static TextMeshProUGUI? _value, _status;
    private static string? _saveError;

    internal static bool IsVisible => _panel != null && _panel.activeInHierarchy;

    internal static void Create(Transform parent)
    {
        _panel = Element("BloodAscendant_Settings", parent, 0.03f, 0.035f, 0.97f, 0.965f);
        _panel.AddComponent<Image>().color = AscendantTheme.Surface;
        Text(_panel.transform, "Title", "SETTINGS", 26, 0.04f, 0.905f, 0.96f, 0.99f);
        TextMeshProUGUI subtitle = Text(_panel.transform, "Subtitle",
            "Personalize your visuals and manage saved destinations.", 15, 0.04f, 0.855f, 0.96f, 0.905f);
        subtitle.color = AscendantTheme.Muted;
        GameObject row = TeleportSettingsPanel.Card("NoBloodMoonTint", _panel.transform, 0.04f, 0.70f, 0.96f, 0.84f);
        Text(row.transform, "Name", "No BloodMoon Tint", 21, 0.025f, 0.57f, 0.81f, 0.94f);
        TextMeshProUGUI description = Text(row.transform, "Description",
            "Remove the red tint, fog and vignette. Gameplay bonuses stay unchanged.",
            15, 0.025f, 0.28f, 0.81f, 0.57f);
        description.color = AscendantTheme.Muted;
        GameObject control = Element("Switch", row.transform, 1, 0.55f, 1, 0.55f);
        RectTransform controlRect = control.GetComponent<RectTransform>();
        controlRect.pivot = new Vector2(1, 0.5f);
        controlRect.sizeDelta = new Vector2(110, 36);
        controlRect.anchoredPosition = new Vector2(-24, 0);
        _toggle = control.AddComponent<Toggle>();
        GameObject track = Element("Track", control.transform, 0, 0, 1, 1);
        _track = track.AddComponent<Image>();
        AscendantArt.Button(_track);
        _toggle.targetGraphic = _track;
        _toggle.transition = Selectable.Transition.None;
        _toggle.toggleTransition = Toggle.ToggleTransition.None;
        GameObject knob = Element("Knob", track.transform, 0.05f, 0.1f, 0.45f, 0.9f);
        Image knobImage = knob.AddComponent<Image>();
        AscendantArt.Surface(knobImage);
        knobImage.color = AscendantTheme.Text;
        knobImage.raycastTarget = false;
        _knob = knob.GetComponent<RectTransform>();
        _value = Text(control.transform, "Value", "", 15, 0.06f, 0.1f, 0.48f, 0.9f);
        _value.alignment = TextAlignmentOptions.Center;
        _toggle.onValueChanged.AddListener((UnityAction<bool>)Changed);
        _status = Text(row.transform, "Status", "", 13, 0.025f, 0.025f, 0.97f, 0.28f);
        TeleportSettingsPanel.Create(_panel.transform);
        _panel.SetActive(false);
    }

    internal static void Show()
    {
        if (_panel == null) return;
        _panel.SetActive(true);
        if (TeleportSync.CanRequest) TeleportSync.Request(new(BloodAscendant.Shared.TeleportActionKind.View));
        Refresh();
    }

    internal static void Hide()
    {
        if (_panel != null) _panel.SetActive(false);
    }

    internal static void Refresh()
    {
        if (!IsVisible || _toggle == null || _track == null || _knob == null || _value == null || _status == null) return;
        TeleportSettingsPanel.Refresh();
        bool enabled = Plugin.Instance.RemoveBloodMoonTint;
        _toggle.SetIsOnWithoutNotify(enabled);
        _track.color = enabled ? AscendantTheme.Active : AscendantTheme.Raised;
        _knob.anchorMin = new Vector2(enabled ? 0.55f : 0.05f, 0.1f);
        _knob.anchorMax = new Vector2(enabled ? 0.95f : 0.45f, 0.9f);
        _value.text = enabled ? "ON" : "OFF";
        _value.rectTransform.anchorMin = new Vector2(enabled ? 0.06f : 0.52f, 0.1f);
        _value.rectTransform.anchorMax = new Vector2(enabled ? 0.48f : 0.94f, 0.9f);
        string? error = _saveError ?? BloodMoonTint.Error;
        _status.text = error ?? (enabled
            ? "Applies automatically when entering the game."
            : "Original blood moon visuals enabled.");
        _status.color = error is null ? AscendantTheme.Muted : Color.Lerp(AscendantTheme.Blood, AscendantTheme.Text, 0.45f);
    }

    private static void Changed(bool enabled)
    {
        Plugin.Instance.TrySetBloodMoonTint(enabled, out _saveError);
        Refresh();
    }

    internal static void Reset()
    {
        TeleportSettingsPanel.Reset();
        if (_panel != null) UnityEngine.Object.Destroy(_panel);
        _panel = null;
        _toggle = null;
        _track = null;
        _knob = null;
        _value = _status = null;
        _saveError = null;
    }

    private static GameObject Element(string name, Transform parent, float left, float bottom, float right, float top)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        RectTransform rect = element.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return element;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string text, float size,
        float left, float bottom, float right, float top)
    {
        TextMeshProUGUI label = Element(name, parent, left, bottom, right, top).AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 11;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.color = AscendantTheme.Text;
        label.raycastTarget = false;
        return label;
    }
}
