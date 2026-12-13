using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class MinimapIconView
{
    private static Sprite? _disc;
    private static Texture2D? _texture;
    private static readonly List<GameObject> Tooltips = new();
    private static readonly Dictionary<MenuSection, Sprite> Symbols = new();
    private static readonly List<Texture2D> SymbolTextures = new();

    internal static RectTransform Create(Transform parent, MenuSection section, Image? nativeButton, UnityAction click)
    {
        GameObject root = Element(section.ToString(), parent);
        Image background = root.AddComponent<Image>();
        background.sprite = nativeButton != null ? nativeButton.sprite : Disc();
        background.color = nativeButton != null ? nativeButton.color : Color.white;
        if (nativeButton != null) background.type = nativeButton.type;
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(24, 24);
        Button button = root.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(click);
        GameObject symbol = Element("Symbol", root.transform);
        Image symbolImage = symbol.AddComponent<Image>();
        symbolImage.sprite = Symbol(section);
        symbolImage.raycastTarget = false;
        RectTransform symbolRect = symbol.GetComponent<RectTransform>();
        symbolRect.anchorMin = symbolRect.anchorMax = new Vector2(0.5f, 0.5f);
        symbolRect.sizeDelta = new Vector2(16, 16);

        GameObject tooltip = Element("Tooltip", root.transform);
        Image backdrop = tooltip.AddComponent<Image>();
        backdrop.color = AscendantTheme.Ink;
        backdrop.raycastTarget = false;
        AscendantTheme.Outline(tooltip);
        RectTransform tipRect = tooltip.GetComponent<RectTransform>();
        tipRect.anchorMin = tipRect.anchorMax = new Vector2(0.5f, 0.5f);
        tipRect.pivot = new Vector2(1, 0.5f);
        tipRect.anchoredPosition = new Vector2(-16, 0);
        tipRect.sizeDelta = new Vector2(110, 24);
        GameObject textObject = Element("Label", tooltip.transform);
        TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
        label.text = section == MenuSection.Collection ? "SUMMONS" : section.ToString().ToUpperInvariant();
        label.fontSize = 11;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = 11;
        label.alignment = TextAlignmentOptions.Center;
        label.color = AscendantTheme.Text;
        label.raycastTarget = false;
        RectTransform labelRect = textObject.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        tooltip.SetActive(false);
        Tooltips.Add(tooltip);

        EventTrigger trigger = root.AddComponent<EventTrigger>();
        AddHover(trigger, EventTriggerType.PointerEnter, () => tooltip.SetActive(true));
        AddHover(trigger, EventTriggerType.PointerExit, () => tooltip.SetActive(false));
        return rect;
    }

    internal static void Reset()
    {
        Tooltips.Clear();
        foreach (Sprite sprite in Symbols.Values)
            if (sprite != null) UnityEngine.Object.Destroy(sprite);
        foreach (Texture2D texture in SymbolTextures)
            if (texture != null) UnityEngine.Object.Destroy(texture);
        Symbols.Clear();
        SymbolTextures.Clear();
        if (_disc != null) UnityEngine.Object.Destroy(_disc);
        if (_texture != null) UnityEngine.Object.Destroy(_texture);
        _disc = null;
        _texture = null;
    }

    internal static void HideTooltips()
    {
        foreach (GameObject tooltip in Tooltips)
            if (tooltip != null) tooltip.SetActive(false);
    }

    internal static void SetSize(RectTransform rect, float size)
    {
        if (Mathf.Approximately(rect.sizeDelta.x, size)) return;
        rect.sizeDelta = new Vector2(size, size);
        Transform symbol = rect.Find("Symbol");
        symbol.localScale = Vector3.one * (size / 24);
        RectTransform tooltip = rect.Find("Tooltip").GetComponent<RectTransform>();
        tooltip.anchoredPosition = new Vector2(-size / 2 - 4, 0);
    }

    private static void AddHover(EventTrigger trigger, EventTriggerType type, Action action)
    {
        EventTrigger.Entry entry = new() { eventID = type };
        entry.callback.AddListener((UnityAction<BaseEventData>)(_ => action()));
        trigger.triggers.Add(entry);
    }

    private static Sprite Disc()
    {
        if (_disc != null) return _disc;
        Texture2D texture = new(64, 64, TextureFormat.RGBA32, false);
        try
        {
            texture.filterMode = FilterMode.Bilinear;
            var pixels = texture.GetPixels32();
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = x - 31.5f;
                float dy = y - 31.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(32 - distance) * 255);
                pixels[y * 64 + x] = distance > 28
                    ? new Color32(48, 48, 48, alpha)
                    : new Color32(15, 15, 15, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            if (sprite == null) throw new InvalidOperationException("Could not create the minimap icon background.");
            _texture = texture;
            _disc = sprite;
            return sprite;
        }
        catch
        {
            UnityEngine.Object.Destroy(texture);
            throw;
        }
    }

    private static Sprite Symbol(MenuSection section)
    {
        if (Symbols.TryGetValue(section, out Sprite? existing) && existing != null) return existing;
        if (section is not (MenuSection.Collection or MenuSection.Board or MenuSection.Settings))
            throw new ArgumentOutOfRangeException(nameof(section));
        const int dimension = 48;
        const int samples = 4;
        Texture2D texture = new(dimension, dimension, TextureFormat.RGBA32, true);
        try
        {
            texture.filterMode = FilterMode.Trilinear;
            var pixels = texture.GetPixels32();
            for (int y = 0; y < dimension; y++)
            for (int x = 0; x < dimension; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < samples; sy++)
                for (int sx = 0; sx < samples; sx++)
                    if (MinimapSymbolShape.Contains(section,
                        (x + (sx + 0.5f) / samples) * 24 / dimension,
                        (y + (sy + 0.5f) / samples) * 24 / dimension))
                        covered++;
                pixels[y * dimension + x] = new Color32(184, 184, 184,
                    (byte)(covered * 255 / (samples * samples)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, dimension, dimension), new Vector2(0.5f, 0.5f));
            if (sprite == null) throw new InvalidOperationException($"Could not create the {section} minimap icon.");
            Symbols.Add(section, sprite);
            SymbolTextures.Add(texture);
            return sprite;
        }
        catch
        {
            UnityEngine.Object.Destroy(texture);
            throw;
        }
    }

    private static GameObject Element(string name, Transform parent)
    {
        GameObject element = new(name);
        element.layer = parent.gameObject.layer;
        element.transform.SetParent(parent, false);
        return element;
    }
}
