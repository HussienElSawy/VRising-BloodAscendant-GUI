using System.Diagnostics;
using BloodAscendant.Shared;
using ProjectM;
using ProjectM.Network;
using ProjectM.UI;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class HudProgressPanel
{
    private static GameObject? _root, _actions;
    private static TextMeshProUGUI? _player, _familiar;
    private static TextMeshProUGUI? _playerLevel, _familiarLevel;
    private static TextMeshProUGUI? _playerExperience, _familiarExperience;
    private static TextMeshProUGUI? _familiarStats;
    private static RectTransform? _playerFill, _familiarFill;
    private static readonly TextMeshProUGUI?[] SkillNames = new TextMeshProUGUI?[2];
    private static readonly TextMeshProUGUI?[] SkillCooldowns = new TextMeshProUGUI?[2];
    private static readonly Image?[] SkillIcons = new Image?[2];
    private static float _skillsReceivedAt;
    private static Button? _action;
    private static TextMeshProUGUI? _actionLabel;
    private static TextMeshProUGUI? _powerLabel;
    private static readonly VbloodPowerState Power = new();
    private static bool _dismissMode;
    private static HudStatusView? _status;
    private static FamiliarProgressView? _progress;
    private static World? _world;
    private static bool _nameWarning;
    private static float _nextNameRefresh;
    private static float _nextPositionRefresh, _nextNativeSearch;
    private static MiniMapHUDParent? _minimap;
    private static AlertsParent? _alerts;
    private static bool _placementWarning;
    private static string _familiarMessage = "FAMILIAR STATUS UNAVAILABLE";

    internal static bool IsVisible => _root != null && _root.activeInHierarchy;
    internal static bool NeedsPreference => IsVisible && _status?.Familiar == HudFamiliarState.None &&
        !CollectionSync.PreferenceKnown;

    internal static void Create(Transform parent, World world)
    {
        _world = world;
        _root = Element("BloodAscendant_ProgressHUD", parent);
        RectTransform root = _root.AddComponent<RectTransform>();
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1, 1);
        root.anchoredPosition = new Vector2(-10, -440);
        root.sizeDelta = new Vector2(318, HudProgressDisplay.PanelHeight);
        Image background = _root.AddComponent<Image>();
        background.color = AscendantTheme.HudBackground;
        background.raycastTarget = false;
        AscendantArt.Button(background);
        _player = Label(_root.transform, "Player", 0.86f, 0.96f);
        _player.fontSize = _player.fontSizeMax = 16;
        _playerLevel = Label(_root.transform, "PlayerLevel", 0.745f, 0.845f);
        Anchors(_playerLevel.gameObject, 0.06f, 0.745f, 0.42f, 0.845f);
        _playerFill = Bar(_root.transform, "PlayerXP", 0.715f, 0.73f);
        _playerExperience = Label(_root.transform, "PlayerExperience", 0.745f, 0.845f);
        Anchors(_playerExperience.gameObject, 0.43f, 0.745f, 0.94f, 0.845f);
        _playerExperience.alignment = TextAlignmentOptions.MidlineRight;
        _playerExperience.fontSize = _playerExperience.fontSizeMax = 11;
        _playerExperience.fontSizeMin = 9;
        for (int index = 0; index < 2; index++)
        {
            float bottom = index == 0 ? 0.62f : 0.53f;
            float top = bottom + 0.08f;
            Image icon = TeleportSettingsPanel.Element("SkillIcon" + index, _root.transform,
                0.06f, bottom, 0.12f, top).AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            SkillIcons[index] = icon;
            SkillNames[index] = Label(_root.transform, "SkillName" + index, bottom, top);
            Anchors(SkillNames[index]!.gameObject, 0.14f, bottom, 0.75f, top);
            SkillNames[index]!.fontSize = SkillNames[index]!.fontSizeMax = 12;
            SkillNames[index]!.fontSizeMin = 9;
            SkillCooldowns[index] = Label(_root.transform, "SkillCooldown" + index, bottom, top);
            Anchors(SkillCooldowns[index]!.gameObject, 0.76f, bottom, 0.94f, top);
            SkillCooldowns[index]!.alignment = TextAlignmentOptions.MidlineRight;
            SkillCooldowns[index]!.fontSize = SkillCooldowns[index]!.fontSizeMax = 11;
            SkillCooldowns[index]!.fontSizeMin = 8;
        }
        GameObject divider = Element("Divider", _root.transform);
        Image line = divider.AddComponent<Image>();
        line.color = AscendantTheme.Border;
        line.raycastTarget = false;
        Anchors(divider, 0.06f, 0.505f, 0.94f, 0.51f);
        _familiar = Label(_root.transform, "Familiar", 0.395f, 0.485f);
        _familiar.fontSize = _familiar.fontSizeMax = 14;
        _familiarLevel = Label(_root.transform, "FamiliarLevel", 0.295f, 0.375f);
        Anchors(_familiarLevel.gameObject, 0.06f, 0.295f, 0.42f, 0.375f);
        _familiarFill = Bar(_root.transform, "FamiliarXP", 0.265f, 0.28f);
        _familiarExperience = Label(_root.transform, "FamiliarExperience", 0.295f, 0.375f);
        Anchors(_familiarExperience.gameObject, 0.43f, 0.295f, 0.94f, 0.375f);
        _familiarExperience.alignment = TextAlignmentOptions.MidlineRight;
        _familiarExperience.fontSize = _familiarExperience.fontSizeMax = 11;
        _familiarExperience.fontSizeMin = 9;
        _familiarStats = Label(_root.transform, "FamiliarStats", .145f, .255f);
        _familiarStats.fontSize = _familiarStats.fontSizeMax = 11;
        _familiarStats.fontSizeMin = 9;
        _actions = TeleportSettingsPanel.Element("FamiliarActions", _root.transform, 0.06f, 0.025f, 0.94f, 0.13f);
        _action = TeleportSettingsPanel.Button(_actions.transform, "FamiliarAction", 0, 0, .36f, 1,
            UseFamiliarAction, out _actionLabel);
        _powerLabel = Label(_actions.transform, "VbloodPower", 0, 1);
        Anchors(_powerLabel.gameObject, .4f, 0, 1, 1);
        _powerLabel.fontSize = _powerLabel.fontSizeMax = 11;
        _powerLabel.fontSizeMin = 9;
        Unavailable();
    }

    internal static void SetVisible(bool visible)
    {
        if (_root == null || _root.activeSelf == visible) return;
        _root.SetActive(visible);
        if (visible) _nextPositionRefresh = 0;
    }

    internal static void SetSnapshot(HudStatusView status, FamiliarProgressView? progress)
    {
        Power.Set(status.FamiliarPowerBasisPoints, Stopwatch.GetTimestamp(), 4 * Stopwatch.Frequency);
        _status = status;
        _skillsReceivedAt = Time.realtimeSinceStartup;
        _progress = progress;
        _familiarMessage = "FAMILIAR STATUS UNAVAILABLE";
        _nextNameRefresh = 0;
        Render();
    }

    internal static void Unavailable()
    {
        Power.Clear();
        _status = null;
        _progress = null;
        _familiarMessage = "FAMILIAR STATUS UNAVAILABLE";
        Render();
    }

    internal static void ActionStatus(string message)
    {
        Power.Clear();
        if (_status is HudStatusView status)
            _status = status with { Familiar = HudFamiliarState.Unavailable, PrefabId = null, FamiliarPowerBasisPoints = 0, FamiliarStats = null };
        _progress = null;
        _familiarMessage = message;
        Render();
    }

    internal static void PreferenceChanged() => Render();

    internal static void FamiliarDied()
    {
        Power.Clear();
        _dismissMode = false;
        if (_status is HudStatusView status)
            _status = status with { Familiar = HudFamiliarState.None, PrefabId = null, FamiliarPowerBasisPoints = 0, FamiliarStats = null };
        _progress = null;
        Render();
    }

    internal static void Update()
    {
        Position();
        RefreshAction();
        if (Time.realtimeSinceStartup < _nextNameRefresh) return;
        _nextNameRefresh = Time.realtimeSinceStartup + 1;
        Render();
    }

    internal static void Reset()
    {
        if (_root != null) UnityEngine.Object.Destroy(_root);
        _root = _actions = null;
        _player = _familiar = null;
        _playerLevel = _familiarLevel = null;
        _playerExperience = _familiarExperience = null;
        _familiarStats = null;
        _playerFill = _familiarFill = null;
        Array.Clear(SkillNames, 0, SkillNames.Length);
        Array.Clear(SkillCooldowns, 0, SkillCooldowns.Length);
        Array.Clear(SkillIcons, 0, SkillIcons.Length);
        _skillsReceivedAt = 0;
        _action = null;
        _actionLabel = null;
        _powerLabel = null;
        Power.Clear();
        _dismissMode = false;
        _status = null;
        _progress = null;
        _world = null;
        _nameWarning = false;
        _nextNameRefresh = 0;
        _nextPositionRefresh = _nextNativeSearch = 0;
        _minimap = null;
        _alerts = null;
        _placementWarning = false;
        _familiarMessage = "FAMILIAR STATUS UNAVAILABLE";
    }

    private static void Position()
    {
        if (!IsVisible || Time.realtimeSinceStartup < _nextPositionRefresh) return;
        _nextPositionRefresh = Time.realtimeSinceStartup + 0.25f;
        RectTransform? root = _root!.GetComponent<RectTransform>();
        Canvas? overlay = _root.GetComponentInParent<Canvas>();
        if (root == null || overlay == null || overlay.scaleFactor <= 0) return;
        float bottom = Screen.height - 440 * overlay.scaleFactor;
        try
        {
            if (Time.realtimeSinceStartup >= _nextNativeSearch)
            {
                _nextNativeSearch = Time.realtimeSinceStartup + 5;
                if (_minimap == null) _minimap = UnityEngine.Object.FindObjectOfType<MiniMapHUDParent>();
                if (_alerts == null) _alerts = UnityEngine.Object.FindObjectOfType<AlertsParent>();
            }
            RectTransform? map = null;
            if (_minimap != null)
                map = _minimap.Mask != null ? _minimap.Mask :
                    _minimap.MapTexture != null ? _minimap.MapTexture.rectTransform : null;
            if (TryBottom(map, out float mapBottom))
            {
                bottom = mapBottom;
                if (_alerts != null && _alerts.gameObject.activeInHierarchy)
                    foreach (AlertEntry entry in _alerts.GetComponentsInChildren<AlertEntry>())
                        if (entry != null && IsAlertVisible(entry) &&
                            TryBottom(entry.GetComponent<RectTransform>(), out float alertBottom))
                            bottom = Mathf.Min(bottom, alertBottom);
                _placementWarning = false;
            }
            else if (!_placementWarning)
            {
                Plugin.Instance.Log.LogWarning("Native HUD placement is not ready; progression uses the reserved right-side position while discovery retries.");
                _placementWarning = true;
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or NullReferenceException or Il2CppInterop.Runtime.Il2CppException)
        {
            bottom = Screen.height - 440 * overlay.scaleFactor;
            _minimap = null;
            _alerts = null;
            _nextNativeSearch = 0;
            if (!_placementWarning)
                Plugin.Instance.Log.LogWarning($"Native HUD placement changed; progression uses the reserved right-side position while discovery retries: {exception}");
            _placementWarning = true;
        }
        if (TeleportHud.BottomScreen is float teleportBottom) bottom = Mathf.Min(bottom, teleportBottom);
        root.anchoredPosition = new Vector2(-10, -HudProgressDisplay.TopOffset(Screen.height, overlay.scaleFactor, bottom));
    }

    private static bool IsAlertVisible(AlertEntry entry)
    {
        foreach (Graphic graphic in entry.GetComponentsInChildren<Graphic>())
            if (graphic != null && graphic.isActiveAndEnabled && graphic.color.a > 0.01f &&
                !graphic.canvasRenderer.cull && graphic.canvasRenderer.GetInheritedAlpha() > 0.01f)
                return true;
        return false;
    }

    private static bool TryBottom(RectTransform? rect, out float bottom)
    {
        bottom = float.PositiveInfinity;
        if (rect == null || !rect.gameObject.activeInHierarchy || rect.rect.width <= 0 || rect.rect.height <= 0)
            return false;
        Canvas? canvas = rect.GetComponentInParent<Canvas>();
        if (canvas == null) return false;
        Camera? camera = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : canvas.rootCanvas.worldCamera;
        Rect bounds = rect.rect;
        float left = float.PositiveInfinity, right = float.NegativeInfinity;
        for (int i = 0; i < 4; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(
                new Vector3(i % 2 == 0 ? bounds.xMin : bounds.xMax, i < 2 ? bounds.yMin : bounds.yMax, 0)));
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y)) return false;
            left = Mathf.Min(left, point.x);
            right = Mathf.Max(right, point.x);
            bottom = Mathf.Min(bottom, point.y);
        }
        return right > 0 && left < Screen.width && bottom >= 0 && bottom <= Screen.height;
    }

    private static void Render()
    {
        if (_player == null || _playerLevel == null || _familiar == null || _familiarLevel == null ||
            _playerFill == null || _familiarFill == null || _action == null ||
            _playerExperience == null || _familiarExperience == null || _actions == null) return;
        RefreshAction();
        ProgressionView? p = _status?.Progression;
        HudProgressTrack? track = p.HasValue ? HudProgressDisplay.Track(p.Value) : null;
        RefreshCharacterName();
        _playerLevel.text = p.HasValue ? HudProgressDisplay.Title(p.Value) : "LEVEL UNAVAILABLE";
        _playerExperience.text = track.HasValue
            ? Experience(track.Value.Experience, track.Value.RequiredExperience) : "";
        Fill(_playerFill, track?.Experience ?? 0, track?.RequiredExperience ?? -1);
        RenderSkills();
        int? preferred = HudProgressDisplay.Preferred(_status, CollectionSync.PreferenceKnown, CollectionSync.PreferredPrefab);
        FamiliarProgressView? displayed = null;
        if (_status?.Familiar == HudFamiliarState.Active && _status.Value.PrefabId is int id)
        {
            string name = CollectionVisuals.Resolve(id).Name;
            _familiar.text = name;
            if (_progress is FamiliarProgressView f && f.PrefabId == id) displayed = f;
        }
        else if (preferred is int preferredId)
        {
            string name = CollectionVisuals.Resolve(preferredId).Name;
            FamiliarProgressView? progress = CollectionSync.PreferredProgress;
            _familiar.text = name;
            if (progress is FamiliarProgressView state && state.PrefabId == preferredId) displayed = state;
        }
        else _familiar.text = _status?.Familiar == HudFamiliarState.None
            ? CollectionSync.PreferenceKnown ? "NO PREFERRED FAMILIAR"
                : CollectionSync.PreferenceUnavailable ? "PREFERRED FAMILIAR UNAVAILABLE" : "LOADING PREFERRED..."
            : _familiarMessage;
        _familiarLevel.text = displayed is FamiliarProgressView familiar ? $"Level {familiar.Level}" : "";
        _familiarExperience.text = displayed is FamiliarProgressView experience
            ? Experience(experience.Experience, experience.RequiredExperience)
            : preferred.HasValue || _status?.Familiar == HudFamiliarState.Active ? "XP UNAVAILABLE" : "";
        Fill(_familiarFill, displayed?.Experience ?? 0, displayed?.RequiredExperience ?? -1);
    }

    private static void RenderSkills()
    {
        long elapsed = (long)(Math.Max(0, Time.realtimeSinceStartup - _skillsReceivedAt) * 1000);
        for (int index = 0; index < 2; index++)
        {
            if (SkillNames[index] is not { } name || SkillCooldowns[index] is not { } cooldown ||
                SkillIcons[index] is not { } icon) continue;
            HudSkillRow row = HudProgressDisplay.Skill(_status?.Skills,
                index == 0 ? BoardSkillSide.Offensive : BoardSkillSide.Defensive, elapsed);
            name.text = row.Name;
            cooldown.text = row.Status;
            icon.enabled = row.SkillId != 0;
            if (row.SkillId != 0) icon.sprite = BoardSkillVisuals.Resolve(row.SkillId);
        }
    }

    private static void RefreshCharacterName()
    {
        try
        {
            if (_world == null || !_world.IsCreated ||
                !ConsoleShared.TryGetLocalUserInCurrentWorld(out Entity user, _world) || user == Entity.Null)
                throw new InvalidOperationException("The local character is not available yet.");
            EntityManager entities = _world.EntityManager;
            if (!entities.Exists(user) || !entities.HasComponent<User>(user))
                throw new InvalidOperationException("The local character name is not available yet.");
            string name = entities.GetComponentData<User>(user).CharacterName.ToString();
            if (string.IsNullOrWhiteSpace(name))
                throw new InvalidOperationException("The local character name has not loaded yet.");
            _player!.text = name;
            _nameWarning = false;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NullReferenceException or
            Il2CppInterop.Runtime.Il2CppException)
        {
            _player!.text = "CHARACTER UNAVAILABLE";
            if (!_nameWarning)
                Plugin.Instance.Log.LogWarning($"Progression HUD character name is unavailable; retrying: {exception}");
            _nameWarning = true;
        }
    }

    private static void RefreshAction()
    {
        if (_action == null || _actionLabel == null) return;
        bool available = CollectionSync.PreferredPrefab is int preferred && CollectionSync.CanSummonPreferred(preferred);
        HudFamiliarAction action = HudProgressDisplay.Action(_status, CollectionSync.CanRequest,
            available, CollectionSync.Availability.CanDismiss, _dismissMode);
        _dismissMode = action.Dismiss;
        _action.interactable = action.Enabled;
        _actionLabel.text = _dismissMode ? "DISMISS" : CollectionSync.CooldownSeconds > 0
            ? $"SUMMON ({CollectionSync.CooldownSeconds}s)" : "SUMMON";
        if (_powerLabel != null)
        {
            long now = Stopwatch.GetTimestamp();
            _powerLabel.text = Power.HudLabel(_status?.Familiar, now);
            _powerLabel.color = _status?.Familiar == HudFamiliarState.Active && Power.Read(now) > 0
                ? AscendantTheme.Gold : AscendantTheme.Muted;
        }
        if (_familiarStats != null)
            _familiarStats.text = HudProgressDisplay.FamiliarStats(_status,
                (long)(Math.Max(0, Time.realtimeSinceStartup - _skillsReceivedAt) * 1000));
    }

    private static void UseFamiliarAction()
    {
        RefreshAction();
        if (_action == null || !_action.interactable) return;
        if (_dismissMode) DismissActive();
        else SummonPreferred();
    }

    private static void SummonPreferred()
    {
        int? preferred = HudProgressDisplay.Preferred(_status, CollectionSync.PreferenceKnown, CollectionSync.PreferredPrefab);
        if (_status?.Familiar == HudFamiliarState.None &&
            preferred is int id && CollectionSync.CanSummonPreferred(id)) CollectionSync.Summon(id);
    }

    private static void DismissActive()
    {
        if (_status?.Familiar == HudFamiliarState.Active && CollectionSync.CanRequest)
            CollectionSync.Dismiss();
    }

    private static string Experience(long current, long required) => required == 0 ? "MAX" : $"{current:N0} / {required:N0} XP";

    private static void Fill(RectTransform fill, long current, long required)
    {
        float fraction = required == 0 ? 1 : required > 0 ? Mathf.Clamp01((float)((double)current / required)) : 0;
        fill.anchorMax = new Vector2(fraction, 1);
    }

    private static TextMeshProUGUI Label(Transform parent, string name, float bottom, float top)
    {
        GameObject element = Element(name, parent);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.fontSize = 13;
        label.color = AscendantTheme.Text;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;
        label.richText = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10;
        label.fontSizeMax = 13;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        Anchors(element, 0.06f, bottom, 0.94f, top);
        return label;
    }

    private static RectTransform Bar(Transform parent, string name, float bottom, float top)
    {
        GameObject track = Element(name, parent);
        Image bg = track.AddComponent<Image>();
        bg.color = AscendantTheme.Ink;
        bg.raycastTarget = false;
        Anchors(track, 0.06f, bottom, 0.94f, top);
        GameObject fill = Element("Fill", track.transform);
        Image image = fill.AddComponent<Image>();
        image.color = AscendantTheme.Progress;
        image.raycastTarget = false;
        Anchors(fill, 0, 0, 0, 1);
        return fill.GetComponent<RectTransform>();
    }

    private static GameObject Element(string name, Transform parent)
    {
        var element = new GameObject(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static void Anchors(GameObject element, float left, float bottom, float right, float top)
    {
        RectTransform rect = element.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
