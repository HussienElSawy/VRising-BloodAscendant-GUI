using ProjectM.UI;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class AscendantMenu
{
    private static readonly Dictionary<MenuSection, Image> Tabs = new();
    private static readonly List<RectTransform> MinimapButtons = new();
    private static readonly MenuSection[] MinimapSections =
        { MenuSection.Collection, MenuSection.Board, MenuSection.Settings };
    private const int UiLayer = 5;
    // Above the game's HUD and menu canvases so the launcher is not hidden behind native menus.
    private const int SortingOrder = 30000;

    private static readonly MenuNavigation Navigation = new();
    private static GameObject? _root;
    private static GameObject? _launcher;
    private static GameObject? _minimapControls;
    private static MiniMapHUDParent? _minimap;
    private static GameObject? _window;
    private static TextMeshProUGUI? _title;
    private static UICanvasBase? _canvas;
    private static NativeMenuStyle? _nativeStyle;
    private static World? _world;
    private static float _nextMinimapSearch;
    private static float _nextStyleSearch;
    private static bool _minimapWarning, _positionReported, _minimapPositionValid, _foundStyleThisOpen;
    private static bool _nativeHeaderApplied;


    internal static bool HasView => _root != null && _launcher != null && _window != null;

    internal static void Create(UICanvasBase canvas, World world)
    {
        if (canvas == null) throw new InvalidOperationException("The game canvas is not available.");
        _canvas = canvas;
        _world = world ?? throw new ArgumentNullException(nameof(world));
        Transform parent = CreateRoot();
        HudProgressPanel.Create(parent, world);
        TeleportHud.Create(parent);
        try { _nativeStyle = NativeMenuStyle.Find(canvas); }
        catch (Exception exception)
        {
            Plugin.Instance.Log.LogWarning($"Could not reuse native menu artwork: {exception.Message}");
        }
        if (_nativeStyle?.HasHeaderArtwork != true)
            Plugin.Instance.Log.LogInfo("Native character-menu artwork is not yet available; keeping fallback artwork and retrying when the Character menu opens.");

        _launcher = Element("BloodAscendant_MenuButton", parent);
        RectTransform launcher = _launcher.AddComponent<RectTransform>();
        launcher.anchorMin = Vector2.zero;
        launcher.anchorMax = Vector2.zero;
        launcher.pivot = Vector2.zero;
        launcher.anchoredPosition = new Vector2(20, 60);
        launcher.sizeDelta = new Vector2(116, 28);
        _launcher.AddComponent<Image>().color = AscendantTheme.Button;
        Text(_launcher.transform, "Label", "ASCENDANT", 12);
        _launcher.AddComponent<Button>().onClick.AddListener((UnityAction)Open);

        _window = Element("BloodAscendant_Menu", parent);
        RectTransform window = _window.AddComponent<RectTransform>();
        window.anchorMin = new Vector2(0.04f, 0.09f);
        window.anchorMax = new Vector2(0.96f, 0.91f);
        window.offsetMin = Vector2.zero;
        window.offsetMax = Vector2.zero;
        Image frame = _window.AddComponent<Image>();
        AscendantArt.Frame(frame);
        frame.color = Color.white;
        GameObject windowInterior = Element("Interior", _window.transform);
        Image interior = windowInterior.AddComponent<Image>();
        AscendantArt.Surface(interior);
        interior.color = AscendantTheme.Window;
        interior.raycastTarget = false;
        Anchors(windowInterior, 0.008f, 0.012f, 0.992f, 0.988f);

        GameObject header = Element("Header", _window.transform);
        Image headerImage = header.AddComponent<Image>();
        headerImage.color = AscendantTheme.Header;
        Anchors(header, 0, 0.9f, 1, 1);
        GameObject fallback = Element("FallbackArtwork", header.transform);
        fallback.AddComponent<RectTransform>();
        Anchors(fallback, 0, 0, 1, 1);
        GameObject headerRule = Element("Rule", fallback.transform);
        Image rule = headerRule.AddComponent<Image>();
        rule.color = AscendantTheme.Border;
        rule.raycastTarget = false;
        Anchors(headerRule, 0.015f, 0.02f, 0.985f, 0.045f);
        foreach (bool left in new[] { true, false })
        {
            GameObject accent = Element(left ? "AccentLeft" : "AccentRight", fallback.transform);
            Image accentLine = accent.AddComponent<Image>();
            accentLine.color = AscendantTheme.Danger;
            accentLine.raycastTarget = false;
            Anchors(accent, left ? 0.045f : 0.63f, 0.62f, left ? 0.37f : 0.955f, 0.635f);
        }
        Image crest = AscendantArt.Header(fallback.transform, 0.58f, 1.18f);
        crest.color = Color.white;
        TextMeshProUGUI title = Text(header.transform, "Title", "Blood Ascendant", 26);
        Anchors(title.gameObject, 0.18f, 0.20f, 0.82f, 0.82f);
        title.alignment = TextAlignmentOptions.Center;
        title.color = AscendantTheme.Text;
        _title = title;

        GameObject close = Element("Close", header.transform);
        Image closeImage = close.AddComponent<Image>();
        closeImage.color = AscendantTheme.Danger;
        AscendantArt.Button(closeImage);
        Anchors(close, 0.92f, 0.12f, 0.985f, 0.88f);
        Text(close.transform, "Label", "X", 16);
        close.AddComponent<Button>().onClick.AddListener((UnityAction)Close);

        GameObject navigation = Element("Sections", _window.transform);
        navigation.AddComponent<Image>().color = AscendantTheme.Ink;
        Anchors(navigation, 0.02f, 0.81f, 0.98f, 0.89f);
        MenuSection[] sections = { MenuSection.Progression, MenuSection.Collection, MenuSection.Board,
            MenuSection.Settings };
        for (int i = 0; i < sections.Length; i++)
        {
            MenuSection section = sections[i];
            GameObject tab = Element(section.ToString(), navigation.transform);
            Image image = tab.AddComponent<Image>();
            AscendantArt.Tab(image, false);
            Anchors(tab, i / (float)sections.Length + 0.004f, 0,
                (i + 1) / (float)sections.Length - 0.004f, 0.95f);
            Text(tab.transform, "Label", section == MenuSection.Collection ? "Summons" :
                section == MenuSection.Progression ? "Character" : section.ToString(), 16);
            Button tabButton = tab.AddComponent<Button>();
            tabButton.transition = Selectable.Transition.None;
            tabButton.onClick.AddListener((UnityAction)(() => Select(section)));
            Tabs.Add(section, image);
        }

        GameObject content = Element("Content", _window.transform);
        content.AddComponent<RectTransform>();
        Anchors(content, 0.02f, 0.02f, 0.98f, 0.8f);
        FamiliarCollectionPanel.Create(content.transform);
        ProgressionPanel.Create(content.transform);
        BoardPanel.Create(content.transform);
        SettingsPanel.Create(content.transform);
        _nativeStyle?.ApplyTypography(parent);
        TryApplyNativeHeader();

        Navigation.Reset();
        _launcher.SetActive(false);
        _window.SetActive(false);
    }

    internal static void Update(HUDMenuType nativeMenu)
    {
        if (_launcher == null || _window == null) return;
        TryRefreshNativeStyle(nativeMenu);
        HudProgressPanel.SetVisible(nativeMenu == HUDMenuType.None && !Navigation.IsOpen);
        HudProgressPanel.Update();
        TeleportHud.Update(nativeMenu == HUDMenuType.None && !Navigation.IsOpen);
        SettingsPanel.Refresh();
        TryAttachMinimap();
        PositionMinimapControls();
        bool eligible = nativeMenu == HUDMenuType.CharacterInfo || nativeMenu == HUDMenuType.FullscreenMenu;
        if (Navigation.UpdateNativeMenu(eligible, (int)nativeMenu) || (_window.activeSelf && !Navigation.IsOpen)) Close();
        if (_minimapControls != null)
        {
            bool showControls = _minimapPositionValid && !Navigation.IsOpen;
            if (_minimapControls.activeSelf != showControls)
            {
                if (!showControls) MinimapIconView.HideTooltips();
                _minimapControls.SetActive(showControls);
            }
        }
        bool showFallback = (_minimapControls == null || !_minimapControls.activeInHierarchy) && Navigation.LauncherVisible;
        if (_launcher.activeSelf != showFallback) _launcher.SetActive(showFallback);
    }

    // A dedicated overlay canvas avoids depending on the layout, sorting and visibility of native HUD containers.
    private static Transform CreateRoot()
    {
        _root = new GameObject("BloodAscendant_Root");
        _root.layer = UiLayer;
        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();
        return _root.transform;
    }

    internal static string Describe(HUDMenuType nativeMenu)
    {
        if (_root == null || _launcher == null || _window == null) return $"{nativeMenu}; interface not created";
        return $"{nativeMenu}; minimap controls={_minimapControls != null}, launcher active={_launcher.activeSelf}/{_launcher.activeInHierarchy}, " +
            $"window open={_window.activeSelf}, overlay active={_root.activeInHierarchy}";
    }

    internal static void Reset()
    {
        HudProgressPanel.Reset();
        TeleportHud.Reset();
        SettingsPanel.Reset();
        if (_launcher != null)
        {
            _launcher.SetActive(false);
            UnityEngine.Object.Destroy(_launcher);
        }
        if (_window != null)
        {
            _window.SetActive(false);
            UnityEngine.Object.Destroy(_window);
        }
        if (_root != null) UnityEngine.Object.Destroy(_root);
        if (_minimapControls != null) UnityEngine.Object.Destroy(_minimapControls);
        _root = null;
        _launcher = null;
        _minimapControls = null;
        _minimap = null;
        _window = null;
        _title = null;
        _canvas = null;
        _nativeStyle = null;
        _world = null;
        _nextMinimapSearch = 0;
        _nextStyleSearch = 0;
        _minimapWarning = false;
        _positionReported = false;
        _minimapPositionValid = false;
        _foundStyleThisOpen = false;
        _nativeHeaderApplied = false;
        MinimapButtons.Clear();
        MinimapIconView.Reset();
        AscendantArt.Reset();
        Tabs.Clear();
        Navigation.Reset();
    }

    private static void Open()
    {
        if (_window == null || !Navigation.TryOpen()) return;
        if (_launcher != null) _launcher.SetActive(false);
        _window.SetActive(true);
        _window.transform.SetAsLastSibling();
        ShowSection(Navigation.Section);
    }

    private static void TryAttachMinimap()
    {
        if (_minimapControls != null && _minimap == null)
        {
            UnityEngine.Object.Destroy(_minimapControls);
            _minimapControls = null;
            _minimapPositionValid = false;
            _positionReported = false;
            MinimapButtons.Clear();
            MinimapIconView.Reset();
        }
        if (_minimapControls != null || Time.realtimeSinceStartup < _nextMinimapSearch) return;
        _nextMinimapSearch = Time.realtimeSinceStartup + 5;
        GameObject? controls = null;
        try
        {
            MiniMapHUDParent? minimap = UnityEngine.Object.FindObjectOfType<MiniMapHUDParent>();
            if (minimap == null || minimap.MapTexture == null || _root == null)
            {
                if (!_minimapWarning)
                    Plugin.Instance.Log.LogWarning("Native minimap is unavailable; the character-menu launcher remains enabled while discovery retries.");
                _minimapWarning = true;
                return;
            }
            if (minimap.ZoomInButton == null || minimap.ZoomOutButton == null ||
                minimap.ToggleMapRotationButton == null)
            {
                if (!_minimapWarning)
                    Plugin.Instance.Log.LogWarning("Native minimap buttons are unavailable; the character-menu launcher remains enabled while discovery retries.");
                _minimapWarning = true;
                return;
            }
            Image? nativeButton = minimap.ZoomInButton.GetComponent<Image>();
            Image? nativeOutButton = minimap.ZoomOutButton.GetComponent<Image>();
            bool sharedBackground = nativeButton != null && nativeOutButton != null &&
                nativeButton.color.a > 0 && nativeButton.sprite != null && nativeButton.sprite == nativeOutButton.sprite;
            if (!sharedBackground)
                Plugin.Instance.Log.LogInfo("Native zoom buttons do not share a background sprite; using a neutral minimap icon background.");
            controls = Element("BloodAscendant_MinimapSections", _root.transform);
            RectTransform rect = controls.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            for (int i = 0; i < MinimapSections.Length; i++)
            {
                MenuSection section = MinimapSections[i];
                MinimapButtons.Add(MinimapIconView.Create(controls.transform, section,
                    sharedBackground ? nativeButton : null,
                    (UnityAction)(() => OpenFromMinimap(section))));
            }
            _minimap = minimap;
            _minimapControls = controls;
            _nativeStyle?.ApplyTypography(controls.transform);
            PositionMinimapControls();
            _minimapWarning = false;
            Plugin.Instance.Log.LogInfo("Blood Ascendant section controls created on the overlay for the native minimap.");
        }
        catch (Exception exception)
        {
            if (controls != null) UnityEngine.Object.Destroy(controls);
            MinimapButtons.Clear();
            MinimapIconView.Reset();
            _minimapControls = null;
            _minimap = null;
            if (!_minimapWarning)
                Plugin.Instance.Log.LogWarning($"Could not attach Blood Ascendant minimap controls; the character-menu launcher remains available: {exception}");
            _minimapWarning = true;
        }
    }

    private static void PositionMinimapControls()
    {
        _minimapPositionValid = false;
        if (_minimapControls == null || _minimap == null || _minimap.MapTexture == null || _root == null) return;
        Canvas? overlay = _root.GetComponent<Canvas>();
        Canvas? nativeCanvas = _minimap.GetComponentInParent<Canvas>();
        RectTransform? controls = _minimapControls.GetComponent<RectTransform>();
        if (overlay == null || nativeCanvas == null || controls == null || !_minimap.gameObject.activeInHierarchy) return;
        RectTransform map = _minimap.Mask != null ? _minimap.Mask : _minimap.MapTexture.rectTransform;
        if (!map.gameObject.activeInHierarchy) return;
        Rect bounds = map.rect;
        Camera? camera = nativeCanvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : nativeCanvas.rootCanvas.worldCamera;
        Vector3 centerWorld = map.TransformPoint(new Vector3(bounds.center.x, bounds.center.y, 0));
        Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, centerWorld);
        if (MinimapButtons.Count != MinimapSections.Length) return;
        if (!TryMirrorButton(_minimap.ZoomInButton, camera, center.x, overlay.scaleFactor, out Vector2 first, out float firstSize) ||
            !TryMirrorButton(_minimap.ZoomOutButton, camera, center.x, overlay.scaleFactor, out Vector2 second, out float secondSize) ||
            !TryMirrorButton(_minimap.ToggleMapRotationButton, camera, center.x, overlay.scaleFactor, out Vector2 third, out float thirdSize)) return;
        MinimapIconView.SetSize(MinimapButtons[0], firstSize);
        MinimapIconView.SetSize(MinimapButtons[1], secondSize);
        MinimapIconView.SetSize(MinimapButtons[2], thirdSize);
        MinimapButtons[0].anchoredPosition = first;
        MinimapButtons[1].anchoredPosition = second;
        MinimapButtons[2].anchoredPosition = third;
        _minimapPositionValid = true;
        if (!_positionReported)
        {
            _positionReported = true;
            Plugin.Instance.Log.LogInfo($"Minimap controls aligned with the mirrored native zoom and rotation buttons; center={center}, scale={overlay.scaleFactor:F2}.");
        }
    }

    private static bool TryMirrorButton(Button? button, Camera? camera, float centerX, float scale,
        out Vector2 position, out float size)
    {
        position = default;
        size = 0;
        if (button == null || !button.gameObject.activeInHierarchy) return false;
        RectTransform? rect = button.GetComponent<RectTransform>();
        if (rect == null) return false;
        Rect bounds = rect.rect;
        Vector2 center = RectTransformUtility.WorldToScreenPoint(camera,
            rect.TransformPoint(new Vector3(bounds.center.x, bounds.center.y, 0)));
        Vector2 edge = RectTransformUtility.WorldToScreenPoint(camera,
            rect.TransformPoint(new Vector3(bounds.xMax, bounds.center.y, 0)));
        float screenSize = Vector2.Distance(center, edge) * 2;
        if (!MinimapControlLayout.TryPosition(centerX, center.x, center.y, scale, Screen.width, Screen.height,
            screenSize, out float x, out float y)) return false;
        position = new Vector2(x, y);
        size = screenSize / scale;
        return true;
    }

    private static void OpenFromMinimap(MenuSection section)
    {
        if (_world == null || !_world.IsCreated || _window == null) return;
        try
        {
            HUDMenuType current = HUDMenuManager.GetCurrentMenu(_world);
            bool eligible = current == HUDMenuType.CharacterInfo || current == HUDMenuType.FullscreenMenu;
            if (Navigation.UpdateNativeMenu(eligible, (int)current)) Close();
            if (!Navigation.TryOpenHud(section)) return;
            _window.SetActive(true);
            _window.transform.SetAsLastSibling();
            ShowSection(section);
        }
        catch (Exception exception)
        {
            Close();
            Plugin.Instance.Log.LogError($"Could not open the Blood Ascendant {section} menu: {exception}");
        }
    }

    private static void TryRefreshNativeStyle(HUDMenuType nativeMenu)
    {
        if (nativeMenu != HUDMenuType.CharacterInfo)
        {
            _foundStyleThisOpen = false;
            return;
        }
        if (_foundStyleThisOpen || _canvas == null ||
            _nativeHeaderApplied || Time.realtimeSinceStartup < _nextStyleSearch) return;
        _nextStyleSearch = Time.realtimeSinceStartup + 2;
        try
        {
            NativeMenuStyle? found = NativeMenuStyle.FindOpenCharacter(_canvas);
            if (found is null) return;
            _nativeStyle = found;
            if (_root != null) _nativeStyle.ApplyTypography(_root.transform);
            TryApplyNativeHeader();
            _foundStyleThisOpen = _nativeHeaderApplied;
        }
        catch (Exception exception)
        {
            Plugin.Instance.Log.LogWarning($"Could not inspect the open native character menu: {exception}");
            _nextStyleSearch = Time.realtimeSinceStartup + 30;
        }
    }

    internal static void ApplyTypography(Transform root) => _nativeStyle?.ApplyTypography(root);

    private static void TryApplyNativeHeader()
    {
        if (_title == null || _nativeStyle?.HasHeaderArtwork != true) return;
        try
        {
            _nativeStyle.ApplyHeader(_title);
            _nativeHeaderApplied = true;
            Plugin.Instance.Log.LogInfo("Applied native Character header artwork with original sprites, materials and colors.");
        }
        catch (Exception exception)
        {
            _nextStyleSearch = Time.realtimeSinceStartup + 30;
            Plugin.Instance.Log.LogWarning($"Could not apply native character header artwork; keeping the existing header: {exception}");
        }
    }

    internal static bool TryMinimapControlsLeft(out float left)
    {
        left = float.PositiveInfinity;
        if (!_minimapPositionValid || _minimapControls == null || !_minimapControls.activeInHierarchy) return false;
        foreach (RectTransform button in MinimapButtons)
        {
            if (button == null || !button.gameObject.activeInHierarchy) continue;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null,
                button.TransformPoint(new Vector3(button.rect.xMin, button.rect.center.y, 0)));
            left = Mathf.Min(left, point.x);
        }
        return float.IsFinite(left);
    }

    private static void Close()
    {
        FamiliarCollectionPanel.Hide();
        ProgressionPanel.Hide();
        BoardPanel.Hide();
        SettingsPanel.Hide();
        Navigation.Close();
        if (_window != null) _window.SetActive(false);
        if (_launcher != null) _launcher.SetActive(Navigation.LauncherVisible);
    }

    private static void Select(MenuSection section)
    {
        if (Navigation.Section == section && SectionVisible(section)) return;
        if (Navigation.TrySelect(section)) ShowSection(section);
    }

    private static bool SectionVisible(MenuSection section) => section switch
    {
        MenuSection.Progression => ProgressionPanel.IsVisible,
        MenuSection.Collection => FamiliarCollectionPanel.IsVisible,
        MenuSection.Board => BoardPanel.IsVisible,
        MenuSection.Settings => SettingsPanel.IsVisible,
        _ => false
    };

    private static void ShowSection(MenuSection section)
    {
        FamiliarCollectionPanel.Hide();
        ProgressionPanel.Hide();
        BoardPanel.Hide();
        SettingsPanel.Hide();
        foreach (var tab in Tabs)
            AscendantArt.Tab(tab.Value, tab.Key == section);

        if (section == MenuSection.Progression) ProgressionPanel.Show();
        else if (section == MenuSection.Collection) FamiliarCollectionPanel.Show();
        else if (section == MenuSection.Board) BoardPanel.Show();
        else if (section == MenuSection.Settings) SettingsPanel.Show();
    }

    private static GameObject Element(string name, Transform parent)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, string text, float size)
    {
        GameObject element = Element(name, parent);
        TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = AscendantTheme.Text;
        label.raycastTarget = false;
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
