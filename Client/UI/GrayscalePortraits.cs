using UnityEngine;

namespace BloodAscendant.Client.UI;

internal static class GrayscalePortraits
{
    private sealed record Cached(Sprite Source, Sprite Image, Texture2D Texture);
    private static readonly Dictionary<int, Cached> Images = new();
    private static readonly HashSet<int> Failed = new();
    private const int MaximumDimension = 256;

    internal static Sprite? Get(int prefabId, Sprite source, ref bool createdThisFrame)
    {
        if (Images.TryGetValue(prefabId, out Cached? existing))
        {
            if (existing.Source == source) return existing.Image;
            Release(existing);
            Images.Remove(prefabId);
        }
        if (Failed.Contains(prefabId) || createdThisFrame) return null;
        createdThisFrame = true;
        try
        {
            Cached image = Create(source);
            Images.Add(prefabId, image);
            return image.Image;
        }
        catch (Exception exception)
        {
            Failed.Add(prefabId);
            Plugin.Instance.Log.LogError($"Could not create grayscale V Blood portrait {prefabId}: {exception}");
            return null;
        }
    }

    internal static void Reset()
    {
        foreach (Cached image in Images.Values) Release(image);
        Images.Clear();
        Failed.Clear();
    }

    private static Cached Create(Sprite source)
    {
        PortraitRotation rotation = source.packed ? source.packingRotation switch
        {
            SpritePackingRotation.None => PortraitRotation.None,
            SpritePackingRotation.FlipHorizontal => PortraitRotation.FlipHorizontal,
            SpritePackingRotation.FlipVertical => PortraitRotation.FlipVertical,
            SpritePackingRotation.Rotate180 => PortraitRotation.Rotate180,
            _ => throw new InvalidOperationException("The portrait uses an unsupported atlas rotation.")
        } : PortraitRotation.None;
        Rect rect = source.textureRect;
        Texture texture = source.texture;
        if (texture == null || rect.width <= 0 || rect.height <= 0)
            throw new InvalidOperationException("The portrait texture is unavailable.");
        float scale = Math.Min(1f, MaximumDimension / Math.Max(rect.width, rect.height));
        int width = Math.Max(1, Mathf.RoundToInt(rect.width * scale));
        int height = Math.Max(1, Mathf.RoundToInt(rect.height * scale));
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D? result = null;
        try
        {
            Graphics.Blit(texture, target, new Vector2(rect.width / texture.width, rect.height / texture.height),
                new Vector2(rect.x / texture.width, rect.y / texture.height));
            RenderTexture.active = target;
            result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            var pixels = result.GetPixels32();
            var sourcePixels = new PortraitPixel[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                sourcePixels[i] = new PortraitPixel(pixel.r, pixel.g, pixel.b, pixel.a);
            }
            PortraitPixel[] gray = PortraitPixels.ToGrayscale(sourcePixels, width, height, rotation);
            for (int i = 0; i < pixels.Length; i++)
            {
                PortraitPixel pixel = gray[i];
                pixels[i] = new Color32(pixel.R, pixel.G, pixel.B, pixel.A);
            }
            result.SetPixels32(pixels);
            result.Apply();
            Sprite image = Sprite.Create(result, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
            if (image == null) throw new InvalidOperationException("Could not create grayscale sprite.");
            return new Cached(source, image, result);
        }
        catch
        {
            if (result != null) UnityEngine.Object.Destroy(result);
            throw;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static void Release(Cached cached)
    {
        if (cached.Image != null) UnityEngine.Object.Destroy(cached.Image);
        if (cached.Texture != null) UnityEngine.Object.Destroy(cached.Texture);
    }
}
