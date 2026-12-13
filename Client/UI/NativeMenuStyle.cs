using ProjectM.UI;
using TMPro;
using UnityEngine;

namespace BloodAscendant.Client.UI;

internal sealed class NativeMenuStyle
{
    private readonly TMP_FontAsset _font;
    private readonly NativeHeaderArtwork? _header;
    internal bool HasHeaderArtwork => _header is not null;

    private NativeMenuStyle(TMP_FontAsset font, NativeHeaderArtwork? header)
    {
        _font = font;
        _header = header;
    }

    internal static NativeMenuStyle? Find(UICanvasBase canvas)
    {
        for (int i = 0; i < canvas.HUDMenus.Count; i++)
        {
            HUDMenuMapping mapping = canvas.HUDMenus[i];
            if (mapping.Menu != HUDMenuType.CharacterInfo || mapping.Prefab == null) continue;
            return FindIn(mapping.Prefab.transform);
        }
        return null;
    }

    internal static NativeMenuStyle? FindOpenCharacter(UICanvasBase canvas)
    {
        if (canvas.HUDMenuParent == null) return null;
        Transform? character = canvas.HUDMenuParent.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(candidate => candidate != null && candidate.gameObject.activeInHierarchy &&
                candidate.name.Contains("character", StringComparison.OrdinalIgnoreCase) &&
                (candidate.name.Contains("menu", StringComparison.OrdinalIgnoreCase) ||
                 candidate.name.Contains("info", StringComparison.OrdinalIgnoreCase)));
        return character == null ? null : FindIn(character);
    }

    private static NativeMenuStyle? FindIn(Transform root)
    {
        TextMeshProUGUI[] labels = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        TextMeshProUGUI? title = labels.FirstOrDefault(label => label.font != null &&
            string.Equals(label.text?.Trim(), "Character", StringComparison.OrdinalIgnoreCase)) ??
            labels.FirstOrDefault(label => label.font != null && IsTitle(label));
        return title == null ? null : new NativeMenuStyle(title.font, NativeHeaderArtwork.Capture(root, title));
    }

    internal void ApplyTypography(Transform root)
    {
        foreach (TextMeshProUGUI label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
            label.font = _font;
    }

    internal void ApplyHeader(TextMeshProUGUI title) => _header?.Apply(title);

    private static bool IsTitle(TextMeshProUGUI label)
    {
        Transform? parent = label.transform.parent;
        return parent != null && (string.Equals(parent.name, "Header", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(parent.name, "Title", StringComparison.OrdinalIgnoreCase)) &&
            (string.Equals(label.name, "Title", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(label.name, "MenuTitle", StringComparison.OrdinalIgnoreCase));
    }
}
