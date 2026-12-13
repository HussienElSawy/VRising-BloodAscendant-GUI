using BloodAscendant.Shared;
using UnityEngine;

namespace BloodAscendant.Client.UI;

internal static class BoardSkillVisuals
{
    private static readonly Dictionary<int, (Sprite Sprite, Texture2D Texture)> Custom = new();

    internal static Sprite Resolve(int id)
    {
        _ = BoardSkillCatalog.Get(id);
        if (!Custom.TryGetValue(id, out var custom))
        {
            const int size = 64;
            Texture2D texture = new(size, size, TextureFormat.RGBA32, false);
            Sprite? created = null;
            try
            {
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (BoardSkillIconShape.Contains(id, x * 24f / size, y * 24f / size))
                        pixels[y * size + x] = new Color32(230, 226, 214, 255);
                texture.filterMode = FilterMode.Bilinear;
                texture.SetPixels32(pixels);
                texture.Apply();
                created = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                if (created == null) throw new InvalidOperationException("Could not create the boss skill board symbol.");
                custom = (created, texture);
                Custom.Add(id, custom);
            }
            catch
            {
                if (created != null) UnityEngine.Object.Destroy(created);
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }
        return custom.Sprite;
    }

    internal static void Reset()
    {
        foreach (var art in Custom.Values)
        {
            UnityEngine.Object.Destroy(art.Sprite);
            UnityEngine.Object.Destroy(art.Texture);
        }
        Custom.Clear();
    }
}
