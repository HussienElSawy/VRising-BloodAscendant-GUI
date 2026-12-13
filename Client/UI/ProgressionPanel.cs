using BloodAscendant.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class ProgressionPanel
{
    private static GameObject? _panel;
    private static TextMeshProUGUI? _content;
    private static GameObject? _stats;
    private static TextMeshProUGUI? _characterLabel;
    private static TextMeshProUGUI? _characterXp;
    private static RectTransform? _characterFill;
    private static TextMeshProUGUI? _paragonLabel;
    private static TextMeshProUGUI? _paragonXp;
    private static RectTransform? _paragonFill;
    private static TextMeshProUGUI? _points;
    private static Button? _refresh;
    private static ProgressionView? _progress;
    private static CharacterStatsView? _characterStats;
    private static SigilBonusesView? _glyphBonuses;
    private static bool _glyphEffectsApplied;
    private static TextMeshProUGUI? _mainStats, _offensiveStats, _defensiveStats;
    private static bool _enabled;
    private static string _message = "PROGRESSION UNAVAILABLE\n\nNo compatible progression data received from the server.";
    internal static bool IsVisible => _panel != null && _panel.activeSelf;

    internal static void Create(Transform parent)
    {
        _panel = CreateElement("BloodAscendant_ProgressionPanel", parent, parent.gameObject.layer);
        RectTransform panel = _panel.AddComponent<RectTransform>();
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;

        _content = AddText(_panel.transform, "Status", _message, 18);
        SetAnchors(_content.gameObject, 0.06f, 0.06f, 0.94f, 0.94f);
        _stats = CreateElement("Progress", _panel.transform, _panel.layer);
        _stats.AddComponent<RectTransform>();
        SetAnchors(_stats, 0.02f, 0.02f, 0.98f, 0.98f);
        Transform character = AddSection(_stats.transform, "CharacterFrame", 0.01f, 0.78f, 0.25f, 0.99f);
        Transform paragon = AddSection(_stats.transform, "ParagonFrame", 0.27f, 0.78f, 0.51f, 0.99f);
        _characterLabel = AddText(character, "CharacterLevel", "", 19);
        SetAnchors(_characterLabel.gameObject, 0.03f, 0.62f, 0.97f, 0.96f);
        _characterFill = AddBar(character, "CharacterBar", 0.43f, 0.52f);
        _characterXp = AddText(character, "CharacterExperience", "", 14);
        SetAnchors(_characterXp.gameObject, 0.03f, 0.06f, 0.97f, 0.36f);
        _paragonLabel = AddText(paragon, "ParagonLevel", "", 19);
        SetAnchors(_paragonLabel.gameObject, 0.03f, 0.62f, 0.97f, 0.96f);
        _paragonFill = AddBar(paragon, "ParagonBar", 0.43f, 0.52f);
        _paragonXp = AddText(paragon, "ParagonExperience", "", 14);
        SetAnchors(_paragonXp.gameObject, 0.03f, 0.06f, 0.97f, 0.36f);
        _points = AddText(_stats.transform, "Points", "", 15);
        SetAnchors(_points.gameObject, 0.53f, 0.78f, 0.75f, 0.99f);
        _mainStats = AddStatColumn("MainStats", "MAIN STATS", 0.01f, 0.325f);
        _offensiveStats = AddStatColumn("OffensiveStats", "OFFENSIVE STATS", 0.342f, 0.658f);
        _defensiveStats = AddStatColumn("DefensiveStats", "DEFENSIVE STATS", 0.675f, 0.99f);
        GameObject refresh = CreateElement("Refresh", _panel.transform, _panel.layer);
        Image refreshImage = refresh.AddComponent<Image>();
        refreshImage.color = AscendantTheme.Button;
        AscendantArt.Button(refreshImage);
        SetAnchors(refresh, 0.77f, 0.91f, 0.97f, 0.99f);
        AddText(refresh.transform, "Label", "REFRESH", 11);
        _refresh = refresh.AddComponent<Button>();
        _refresh.onClick.AddListener((UnityAction)(() => { CollectionSync.Request(true); SigilSync.Request(0); }));
        Render();
        _panel.SetActive(false);
    }

    internal static void SyncAvailable()
    {
        _enabled = true;
        if (!CollectionSync.IsPending && !_progress.HasValue) SetMessage("PROGRESSION READY\n\nOpen this panel to refresh.");
        if (_panel != null && _panel.activeInHierarchy) CollectionSync.Request();
    }

    internal static void Loading()
    {
        _message = "LOADING CHARACTER...";
        Render();
    }

    internal static void SetCharacterStats(CharacterStatsView? stats)
    {
        _characterStats = stats;
        Render();
    }

    internal static void SetGlyphBonuses(SigilBonusesView? bonuses, bool effectsApplied = false)
    {
        _glyphBonuses = bonuses;
        _glyphEffectsApplied = bonuses.HasValue && effectsApplied;
        Render();
    }

    internal static void Failed() =>
        SetMessage("PROGRESSION UNAVAILABLE\n\nUse REFRESH to retry.");

    internal static void SetProgress(ProgressionView? view)
    {
        if (view is not ProgressionView progress)
        {
            SetMessage("PROGRESSION NOT READY\n\nUse REFRESH to retry.");
            return;
        }
        _progress = progress;
        Render();
    }

    internal static void Reset()
    {
        DestroyView();
        _progress = null;
        _characterStats = null;
        _glyphBonuses = null;
        _glyphEffectsApplied = false;
        NativeCharacterAttributes.Reset();
        _enabled = false;
        _message = "PROGRESSION UNAVAILABLE\n\nNo compatible progression data received from the server.";
    }

    internal static void DestroyView()
    {
        if (_panel != null) UnityEngine.Object.Destroy(_panel);
        _panel = null;
        _content = null;
        _stats = null;
        _characterLabel = null;
        _characterXp = null;
        _characterFill = null;
        _paragonLabel = null;
        _paragonXp = null;
        _paragonFill = null;
        _points = null;
        _refresh = null;
        _mainStats = _offensiveStats = _defensiveStats = null;
    }

    internal static void Show()
    {
        if (_panel == null) return;
        _panel.SetActive(true);
        CollectionSync.ProgressRefresh.Resume();
        if (_enabled) CollectionSync.Request();
        SigilSync.Request(0);
    }

    internal static void Hide()
    {
        if (_panel != null) _panel.SetActive(false);
    }

    private static void SetMessage(string message)
    {
        _message = message;
        _progress = null;
        Render();
    }

    private static void Render()
    {
        if (_content == null || _stats == null || _refresh == null) return;
        _refresh.interactable = _enabled && CollectionSync.CanRequest;
        bool available = _progress.HasValue;
        _content.text = _message;
        _content.gameObject.SetActive(!available);
        _stats.SetActive(available);
        if (_mainStats != null && _offensiveStats != null && _defensiveStats != null)
        {
            const string unavailable = "Live character stats unavailable.\n\nUse REFRESH to retry.";
            _mainStats.text = _characterStats is null ? unavailable :
                CharacterStatsDisplay.MainStats(_characterStats, _glyphBonuses, NativeCharacterAttributes.Format, _glyphEffectsApplied);
            _offensiveStats.text = _characterStats is null ? unavailable : CharacterStatsDisplay.Offense(_characterStats, NativeCharacterAttributes.Format);
            _defensiveStats.text = _characterStats is null ? unavailable : CharacterStatsDisplay.Defense(_characterStats, NativeCharacterAttributes.Format);
        }
        if (_progress is not ProgressionView progress || _characterLabel == null || _characterXp == null ||
            _characterFill == null || _paragonLabel == null || _paragonXp == null ||
            _paragonFill == null || _points == null) return;

        bool characterMax = progress.CharacterLevel == progress.CharacterMaxLevel;
        bool paragonMax = progress.ParagonLevel == progress.ParagonMaxLevel;
        _characterLabel.text = $"CHARACTER LEVEL  {progress.CharacterLevel} / {progress.CharacterMaxLevel}";
        _characterXp.text = characterMax ? "MAX" :
            $"{progress.CharacterExperience:N0} / {progress.CharacterRequiredExperience:N0} XP";
        SetFill(_characterFill, characterMax, progress.CharacterExperience, progress.CharacterRequiredExperience);
        _paragonLabel.text = $"PARAGON LEVEL  {progress.ParagonLevel} / {progress.ParagonMaxLevel}";
        _paragonXp.text = !characterMax ? "Unlocks at the character level cap" : paragonMax ? "MAX" :
            $"{progress.ParagonExperience:N0} / {progress.ParagonRequiredExperience:N0} XP";
        SetFill(_paragonFill, characterMax && paragonMax,
            characterMax ? progress.ParagonExperience : 0, progress.ParagonRequiredExperience);
        _points.text = $"TOTAL PASSIVE POINTS EARNED  {progress.ParagonLevel}";
    }

    private static void SetFill(RectTransform fill, bool max, long current, long required)
    {
        float fraction = max ? 1f : required <= 0 ? 0f : (float)Math.Clamp((double)current / required, 0d, 1d);
        fill.anchorMax = new Vector2(fraction, 1);
    }

    private static RectTransform AddBar(Transform parent, string name, float bottom, float top)
    {
        GameObject track = CreateElement(name, parent, parent.gameObject.layer);
        track.AddComponent<Image>().color = AscendantTheme.Raised;
        AscendantTheme.Outline(track);
        SetAnchors(track, 0.03f, bottom, 0.97f, top);
        GameObject fill = CreateElement("Fill", track.transform, track.layer);
        fill.AddComponent<Image>().color = AscendantTheme.Progress;
        SetAnchors(fill, 0, 0, 0, 1);
        return fill.GetComponent<RectTransform>();
    }

    private static TextMeshProUGUI AddStatColumn(string name, string title, float left, float right)
    {
        Transform section = AddSection(_stats!.transform, name, left, 0.04f, right, 0.73f);
        TextMeshProUGUI heading = AddText(section, "Title", title + "\n<size=11>SCROLL FOR ALL ATTRIBUTES</size>", 18);
        SetAnchors(heading.gameObject, 0.04f, 0.88f, 0.96f, 0.98f);
        GameObject viewport = CreateElement("Viewport", section, section.gameObject.layer);
        viewport.AddComponent<RectTransform>();
        Image hitArea = viewport.AddComponent<Image>();
        hitArea.color = new Color(0, 0, 0, 0);
        viewport.AddComponent<RectMask2D>();
        SetAnchors(viewport, 0.04f, 0.04f, 0.96f, 0.86f);
        TextMeshProUGUI text = AddText(viewport.transform, "Values", "", 15);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.enableAutoSizing = false;
        RectTransform content = text.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0.02f, 1);
        content.anchorMax = new Vector2(0.98f, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        ScrollRect scroll = viewport.AddComponent<ScrollRect>();
        scroll.viewport = viewport.GetComponent<RectTransform>();
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        scroll.verticalNormalizedPosition = 1;
        return text;
    }

    private static Transform AddSection(Transform parent, string name, float left, float bottom, float right, float top)
    {
        GameObject frame = CreateElement(name, parent, parent.gameObject.layer);
        Image image = frame.AddComponent<Image>();
        image.color = AscendantTheme.Ink;
        image.raycastTarget = false;
        AscendantArt.Button(image);
        SetAnchors(frame, left, bottom, right, top);
        return frame.transform;
    }

    private static GameObject CreateElement(string name, Transform parent, int layer)
    {
        GameObject element = new(name);
        element.layer = layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string text, float size)
    {
        GameObject element = CreateElement(name, parent, parent.gameObject.layer);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = AscendantTheme.Text;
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
