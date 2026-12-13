using UnityEngine;
using UnityEngine.UI;

namespace BloodAscendant.Client.UI;

internal static class AscendantArt
{
    private static Sprite? _surface, _rim, _ornament, _node, _nodeRim, _tab, _selectedTab, _star;
    private static readonly List<Texture2D> Textures = new();

    internal static void Surface(Image image)
    {
        image.sprite = _surface != null ? _surface : _surface = CreateSurface();
        image.type = Image.Type.Sliced;
    }

    internal static void Frame(Image image)
    {
        image.sprite = _rim != null ? _rim : _rim = CreateRim();
        image.type = Image.Type.Sliced;
    }

    internal static void Tab(Image image, bool selected)
    {
        image.sprite = selected
            ? _selectedTab != null ? _selectedTab : _selectedTab = CreateTab(true)
            : _tab != null ? _tab : _tab = CreateTab(false);
        image.type = Image.Type.Sliced;
        image.color = Color.white;
    }

    internal static void Star(Image image)
    {
        image.sprite = _star != null ? _star : _star = CreateStar();
        image.preserveAspect = true;
    }

    internal static void Button(Image image)
    {
        Surface(image);
        GameObject rim = new("MetalRim");
        rim.layer = image.gameObject.layer;
        rim.transform.SetParent(image.transform, false);
        Image overlay = rim.AddComponent<Image>();
        Frame(overlay);
        overlay.raycastTarget = false;
        RectTransform rect = rim.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static void Node(Image image)
    {
        image.sprite = _node != null ? _node : _node = CreateNode(false);
        GameObject rim = new("MetalRim");
        rim.layer = image.gameObject.layer;
        rim.transform.SetParent(image.transform, false);
        Image overlay = rim.AddComponent<Image>();
        overlay.sprite = _nodeRim != null ? _nodeRim : _nodeRim = CreateNode(true);
        overlay.raycastTarget = false;
        RectTransform rect = rim.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static void EmptySocket(Image image)
    {
        image.sprite = _node != null ? _node : _node = CreateNode(false);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    internal static Image Header(Transform parent, float bottom = 0, float top = 1)
    {
        GameObject decoration = new("SilverCrest");
        decoration.layer = parent.gameObject.layer;
        decoration.transform.SetParent(parent, false);
        Image image = decoration.AddComponent<Image>();
        image.sprite = _ornament != null ? _ornament : _ornament = CreateOrnament();
        image.raycastTarget = false;
        RectTransform rect = decoration.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, bottom);
        rect.anchorMax = new Vector2(1, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return image;
    }

    internal static void Reset()
    {
        if (_surface != null) UnityEngine.Object.Destroy(_surface);
        if (_rim != null) UnityEngine.Object.Destroy(_rim);
        if (_ornament != null) UnityEngine.Object.Destroy(_ornament);
        if (_node != null) UnityEngine.Object.Destroy(_node);
        if (_nodeRim != null) UnityEngine.Object.Destroy(_nodeRim);
        if (_tab != null) UnityEngine.Object.Destroy(_tab);
        if (_selectedTab != null) UnityEngine.Object.Destroy(_selectedTab);
        if (_star != null) UnityEngine.Object.Destroy(_star);
        foreach (Texture2D texture in Textures)
            if (texture != null) UnityEngine.Object.Destroy(texture);
        Textures.Clear();
        _surface = _rim = _ornament = _node = _nodeRim = _tab = _selectedTab = _star = null;
    }

    private static Sprite CreateTab(bool selected)
    {
        const int width = 192, height = 56;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int side = Mathf.Min(x, width - 1 - x);
            int cut = y >= height - 7 ? y - (height - 8) : 0;
            if (side < cut) continue;
            bool rim = side < cut + 2 || y < 2 || y >= height - 2;
            bool innerRim = side == cut + 5 || y == 5 || y == height - 6;
            float vertical = y / (float)(height - 1);
            float glow = Mathf.Clamp01(1 - Mathf.Abs((x - width * 0.5f) / (width * 0.5f)));
            float shade = 0.35f + 0.28f * (1 - vertical) + 0.37f * glow;
            pixels[y * width + x] = rim
                ? new Color32((byte)(80 + 95 * vertical), (byte)(92 + 96 * vertical), (byte)(100 + 96 * vertical), 255)
                : innerRim ? new Color32(32, 38, 42, 255)
                : selected ? new Color32((byte)(155 * shade), (byte)(23 * shade), (byte)(33 * shade), 255)
                : new Color32((byte)(20 * shade), (byte)(36 * shade), (byte)(51 * shade), 255);
        }

        return Create(pixels, width, height, new Vector4(10, 10, 10, 10));
    }

    private static Sprite CreateStar()
    {
        const int size = 64;
        var points = Enumerable.Range(0, 10).Select(i =>
        {
            double angle = Math.PI / 2 + i * Math.PI / 5;
            double radius = i % 2 == 0 ? 29 : 13;
            return new Vector2(32 + (float)(radius * Math.Cos(angle)), 32 + (float)(radius * Math.Sin(angle)));
        }).ToArray();
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                if ((points[i].y > y) != (points[j].y > y) &&
                    x < (points[j].x - points[i].x) * (y - points[i].y) /
                        (points[j].y - points[i].y) + points[i].x) inside = !inside;
            if (inside) pixels[y * size + x] = new Color32(255, 255, 255, 255);
        }
        return Create(pixels, size, size, Vector4.zero);
    }

    private static Sprite CreateSurface()
    {
        const int width = 96, height = 48;
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (!Inside(x, y, width, height, 0, 7)) continue;
            float vertical = y / (float)(height - 1);
            float diagonal = Mathf.Clamp01(1 - Mathf.Abs((x / (float)width) - vertical * 0.65f) * 2);
            byte shade = (byte)Mathf.RoundToInt(155 + 62 * vertical + 18 * diagonal);
            pixels[y * width + x] = new Color32(shade, shade, shade, 255);
        }
        return Create(pixels, width, height, new Vector4(9, 9, 9, 9));
    }

    private static Sprite CreateRim()
    {
        const int width = 96, height = 48;
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (!Inside(x, y, width, height, 0, 7) || Inside(x, y, width, height, 2, 5)) continue;
            float light = 0.38f + 0.5f * y / (height - 1);
            pixels[y * width + x] = new Color32((byte)(185 * light), (byte)(199 * light),
                (byte)(208 * light), 235);
        }
        return Create(pixels, width, height, new Vector4(9, 9, 9, 9));
    }

    private static Sprite CreateNode(bool rim)
    {
        const int size = 64;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - 31.5f, dy = y - 31.5f;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            float coverage = rim
                ? Mathf.Clamp01(30.5f - distance) * Mathf.Clamp01(distance - 27.5f)
                : Mathf.Clamp01(30.5f - distance);
            if (coverage <= 0) continue;
            byte shade = (byte)(rim ? 190 : 170 + 70 * y / (size - 1));
            pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(coverage * 255));
        }
        return Create(pixels, size, size, Vector4.zero);
    }

    private static bool Inside(int x, int y, int width, int height, int inset, int corner)
    {
        int left = x - inset, right = width - 1 - inset - x;
        int bottom = y - inset, top = height - 1 - inset - y;
        return left >= 0 && right >= 0 && bottom >= 0 && top >= 0 &&
            left + bottom >= corner && left + top >= corner &&
            right + bottom >= corner && right + top >= corner;
    }

    private static Sprite CreateOrnament()
    {
        const int width = 1024, height = 128;
        Color32[] pixels = new Color32[width * height];
        for (int x = 12; x < width - 12; x++)
        {
            float edge = Mathf.Min(1, Mathf.Min(x - 12, width - 12 - x) / 80f);
            Dot(pixels, width, height, x, 101, 1, (byte)(120 * edge));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            for (int feather = 0; feather < 5; feather++)
            {
                Vector2 start = new(512 + side * (8 + feather * 3), 66 + feather * 3);
                Vector2 control = new(512 + side * (72 + feather * 13), 110 - feather * 2);
                Vector2 end = new(512 + side * (150 + feather * 21), 119 - feather * 4);
                Curve(pixels, width, height, start, control, end, feather == 0 ? 3.8f : 2.4f,
                    (byte)(115 - feather * 12));
                Curve(pixels, width, height, start, control, end, feather == 0 ? 1.2f : 0.8f,
                    (byte)(230 - feather * 19));
            }
            Curve(pixels, width, height, new Vector2(512, 59),
                new Vector2(512 + side * 35, 91), new Vector2(512 + side * 105, 95), 1.4f, 190);
        }
        return Create(pixels, width, height, Vector4.zero);
    }

    private static void Curve(Color32[] pixels, int width, int height, Vector2 start, Vector2 control,
        Vector2 end, float radius, byte alpha)
    {
        for (int i = 0; i <= 256; i++)
        {
            float t = i / 256f;
            Vector2 point = (1 - t) * (1 - t) * start + 2 * (1 - t) * t * control + t * t * end;
            Dot(pixels, width, height, point.x, point.y, radius, alpha);
        }
    }

    private static void Dot(Color32[] pixels, int width, int height, float cx, float cy, float radius, byte alpha)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(cx + radius + 1));
        int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(cy + radius + 1));
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float distance = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            byte coverage = (byte)(alpha * Mathf.Clamp01(radius + 0.5f - distance));
            int index = y * width + x;
            if (coverage > pixels[index].a) pixels[index] = new Color32(190, 207, 218, coverage);
        }
    }

    private static Sprite Create(Color32[] pixels, int width, int height, Vector4 border)
    {
        Texture2D texture = new(width, height, TextureFormat.RGBA32, false);
        try
        {
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
            if (sprite == null) throw new InvalidOperationException("Could not create the interface artwork.");
            Textures.Add(texture);
            return sprite;
        }
        catch
        {
            UnityEngine.Object.Destroy(texture);
            throw;
        }
    }
}
