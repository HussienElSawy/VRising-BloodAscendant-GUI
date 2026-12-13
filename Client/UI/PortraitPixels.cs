namespace BloodAscendant.Client.UI;

internal enum PortraitRotation
{
    None,
    FlipHorizontal,
    FlipVertical,
    Rotate180
}

internal readonly record struct PortraitPixel(byte R, byte G, byte B, byte A);

internal static class PortraitPixels
{
    internal static PortraitPixel[] ToGrayscale(PortraitPixel[] source, int width, int height, PortraitRotation rotation)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (width <= 0 || height <= 0 || (long)width * height != source.Length)
            throw new ArgumentException("Portrait dimensions do not match its pixels.");
        if (!Enum.IsDefined(typeof(PortraitRotation), rotation))
            throw new ArgumentOutOfRangeException(nameof(rotation));

        var result = new PortraitPixel[source.Length];
        bool flipX = rotation is PortraitRotation.FlipHorizontal or PortraitRotation.Rotate180;
        bool flipY = rotation is PortraitRotation.FlipVertical or PortraitRotation.Rotate180;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sourceX = flipX ? width - 1 - x : x;
                int sourceY = flipY ? height - 1 - y : y;
                PortraitPixel pixel = source[sourceY * width + sourceX];
                byte gray = (byte)((54 * pixel.R + 183 * pixel.G + 19 * pixel.B + 128) >> 8);
                result[y * width + x] = new PortraitPixel(gray, gray, gray, pixel.A);
            }
        }
        return result;
    }
}
