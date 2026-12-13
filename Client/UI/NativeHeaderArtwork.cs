using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal sealed class NativeHeaderArtwork
{
    private sealed record Layout(Vector2 Minimum, Vector2 Maximum, Vector2 Pivot, Vector2 Size,
        Vector3 Position, Vector3 Scale, Quaternion Rotation);
    private sealed record Appearance(Sprite? Sprite, Material Material, Color Color, Image.Type Type,
        bool PreserveAspect, bool FillCenter, float PixelsPerUnit, bool UseSpriteMesh,
        Image.FillMethod FillMethod, int FillOrigin, float FillAmount, bool FillClockwise);
    private sealed record Part(string Name, Layout Layout, Appearance? Image, List<Part> Children);
    private readonly Part _root;
    private readonly float _height, _titleY;

    private NativeHeaderArtwork(Part root, float height, float titleY)
    { _root = root; _height = height; _titleY = titleY; }

    internal static NativeHeaderArtwork? Capture(Transform menu, TextMeshProUGUI title)
    {
        var candidate = FindHeader(menu, title);
        if (candidate is null) return null;
        var (parent, images, label) = candidate.Value;
        var parts = new Dictionary<Transform, Part>();
        Part Add(Transform source)
        {
            if (parts.TryGetValue(source, out Part? existing)) return existing;
            RectTransform layout = source.Cast<RectTransform>();
            var part = new Part(source.name, new(layout.anchorMin, layout.anchorMax, layout.pivot,
                layout.sizeDelta, layout.anchoredPosition3D, layout.localScale, layout.localRotation), null, new());
            parts.Add(source, part);
            if (source != parent) Add(source.parent).Children.Add(part);
            return part;
        }
        Part root = Add(parent);
        foreach (Image image in images)
        {
            Part part = Add(image.transform);
            Appearance appearance = new(image.overrideSprite, image.material, image.color, image.type,
                image.preserveAspect, image.fillCenter, image.pixelsPerUnitMultiplier, image.useSpriteMesh,
                image.fillMethod, image.fillOrigin, image.fillAmount, image.fillClockwise);
            Part replacement = part with { Image = appearance };
            if (image.transform == parent) root = replacement;
            else
            {
                List<Part> siblings = Add(image.transform.parent).Children;
                siblings[siblings.IndexOf(part)] = replacement;
            }
            parts[image.transform] = replacement;
        }
        return new(root, parent.rect.height, label.CenterY);
    }

    private static (RectTransform Root, Image[] Images, HeaderArtworkBounds Title)? FindHeader(Transform menu, TextMeshProUGUI title)
    {
        (RectTransform, Image[], HeaderArtworkBounds)? selected = null;
        for (Transform? parent = title.transform.parent; parent != null; parent = parent.parent)
        {
            bool headerOnly = !parent.GetComponentsInChildren<TextMeshProUGUI>(true)
                .Any(label => label != title && !IsControl(label.transform, parent));
            if (!headerOnly && selected is not null) break;
            RectTransform? rect = parent.TryCast<RectTransform>();
            if (rect != null && rect.rect.width > 0 && rect.rect.height > 0)
            {
                HeaderArtworkBounds label = RelativeBounds(parent, title.rectTransform);
                float height = Mathf.Max(label.Height, title.fontSize);
                // Preserve wing sprites outside a compact header, but never copy the whole menu's frame.
                headerOnly &= rect.rect.height <= height * 4;
                if (!headerOnly && selected is not null) break;
                Image[] images = parent.GetComponentsInChildren<Image>(true).Where(image =>
                {
                    if (!image.enabled || image.color.a <= 0 || IsControl(image.transform, parent)) return false;
                    if (headerOnly) return true;
                    HeaderArtworkBounds bounds = RelativeBounds(parent, image.rectTransform);
                    return bounds.Width > 0 && bounds.Height > 0 && bounds.Height <= height * 2 &&
                        bounds.Bottom >= label.CenterY - height * 1.1f &&
                        bounds.Top <= label.CenterY + height * 1.1f &&
                        (bounds.Width >= bounds.Height * 2 || Mathf.Abs(bounds.CenterX - label.CenterX) <= height);
                }).ToArray();
                if (images.Any(image => CenterY(parent, image) > label.CenterY) &&
                    images.Any(image => CenterY(parent, image) < label.CenterY))
                {
                    selected = (rect, images, label);
                    if (!headerOnly) break;
                }
            }
            if (parent == menu) break;
        }
        return selected;
    }

    private static float CenterY(Transform parent, Image image) =>
        RelativeBounds(parent, image.rectTransform).CenterY;

    private static HeaderArtworkBounds RelativeBounds(Transform parent, RectTransform source)
    {
        Rect rect = source.rect;
        Vector3 a = parent.InverseTransformPoint(source.TransformPoint(new Vector3(rect.xMin, rect.yMin, 0)));
        Vector3 b = parent.InverseTransformPoint(source.TransformPoint(new Vector3(rect.xMin, rect.yMax, 0)));
        Vector3 c = parent.InverseTransformPoint(source.TransformPoint(new Vector3(rect.xMax, rect.yMax, 0)));
        Vector3 d = parent.InverseTransformPoint(source.TransformPoint(new Vector3(rect.xMax, rect.yMin, 0)));
        return HeaderArtworkBounds.FromCorners((a.x, a.y), (b.x, b.y), (c.x, c.y), (d.x, d.y));
    }

    private static bool IsControl(Transform node, Transform root)
    {
        for (Transform? current = node; current != null; current = current.parent)
        {
            if (!current.gameObject.activeSelf || current.GetComponent<Selectable>() != null ||
                current.name.Contains("button", StringComparison.OrdinalIgnoreCase) ||
                current.name.Contains("close", StringComparison.OrdinalIgnoreCase)) return true;
            if (current == root) break;
        }
        return false;
    }

    internal void Apply(TextMeshProUGUI title)
    {
        Transform parent = title.transform.parent;
        GameObject artwork = new("NativeArtwork");
        artwork.layer = parent.gameObject.layer;
        artwork.SetActive(false);
        try
        {
            RectTransform rect = artwork.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            Populate(artwork, _root);
            rect.anchorMin = new(0, 0.5f);
            rect.anchorMax = new(1, 0.5f);
            rect.sizeDelta = new(0, _height);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            float titleY = parent.InverseTransformPoint(title.rectTransform.TransformPoint(title.rectTransform.rect.center)).y;
            rect.anchoredPosition3D = new(0, titleY - _titleY, 0);
            title.ForceMeshUpdate(true, true);
            Bounds text = title.textBounds;
            if (!float.IsFinite(text.size.x) || !float.IsFinite(text.size.y) || text.size.x <= 0 || text.size.y <= 0)
                throw new InvalidOperationException("The header title geometry is not ready.");
            GameObject backing = new("TitleBacking");
            backing.layer = artwork.layer;
            RectTransform mask = backing.AddComponent<RectTransform>();
            mask.SetParent(rect, false);
            mask.sizeDelta = new(text.size.x + 24, text.size.y + 2);
            mask.position = title.rectTransform.TransformPoint(text.center);
            Image background = backing.AddComponent<Image>();
            background.color = AscendantTheme.Header;
            background.raycastTarget = false;
            Transform? previous = parent.Find("NativeArtwork");
            if (previous != null && previous != artwork.transform)
            {
                previous.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(previous.gameObject);
            }
            artwork.SetActive(true);
            Transform? fallback = parent.Find("FallbackArtwork");
            if (fallback != null) fallback.gameObject.SetActive(false);
            title.transform.SetAsLastSibling();
            Transform? close = parent.Find("Close");
            if (close != null) close.SetAsLastSibling();
        }
        catch
        {
            UnityEngine.Object.Destroy(artwork);
            throw;
        }
    }

    private static void Populate(GameObject target, Part part)
    {
        RectTransform rect = target.GetComponent<RectTransform>();
        Layout layout = part.Layout;
        rect.anchorMin = layout.Minimum;
        rect.anchorMax = layout.Maximum;
        rect.pivot = layout.Pivot;
        rect.sizeDelta = layout.Size;
        rect.anchoredPosition3D = layout.Position;
        rect.localScale = layout.Scale;
        rect.localRotation = layout.Rotation;
        if (part.Image is Appearance style)
        {
            Image image = target.AddComponent<Image>();
            image.sprite = style.Sprite;
            image.material = style.Material;
            image.color = style.Color;
            image.type = style.Type;
            image.preserveAspect = style.PreserveAspect;
            image.fillCenter = style.FillCenter;
            image.pixelsPerUnitMultiplier = style.PixelsPerUnit;
            image.useSpriteMesh = style.UseSpriteMesh;
            image.fillMethod = style.FillMethod;
            image.fillOrigin = style.FillOrigin;
            image.fillAmount = style.FillAmount;
            image.fillClockwise = style.FillClockwise;
            image.raycastTarget = false;
        }
        foreach (Part child in part.Children)
        {
            GameObject instance = new(child.Name);
            instance.layer = target.layer;
            instance.AddComponent<RectTransform>().SetParent(rect, false);
            Populate(instance, child);
        }
    }
}
