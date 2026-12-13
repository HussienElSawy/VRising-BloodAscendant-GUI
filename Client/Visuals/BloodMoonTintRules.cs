namespace BloodAscendant.Client.Visuals;

internal static class BloodMoonTintRules
{
    private static readonly string[] ContextWords =
        { "blood", "moon", "tint", "hue", "overlay", "post", "fog", "sky", "atmo", "vignette", "grade" };
    internal static bool IsRed(float r, float g, float b, float a) =>
        a > 0.02f && r > 0.1f && r > g * 1.4f && r > b * 1.4f;

    internal static bool IsWarm(float r, float g) => r > 0.02f && r > g * 1.12f;

    internal static bool IsMoonContext(string property, string material, string shader)
    {
        string text = $"{property} {material} {shader}";
        return ContextWords.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsDarkForeground(string? property, string material, string shader) =>
        (shader.Equals("Hidden/Shader/DarkForeground", StringComparison.OrdinalIgnoreCase) ||
         material.Equals("Hidden/Shader/DarkForeground", StringComparison.OrdinalIgnoreCase)) &&
        (property is null || property.Equals("_ForegroundColor", StringComparison.OrdinalIgnoreCase) ||
         property.Equals("_TintColor", StringComparison.OrdinalIgnoreCase) ||
         property.Equals("_OverlayColor", StringComparison.OrdinalIgnoreCase));

    internal static bool IsBloodMoonFog(string profile, string component) =>
        profile.Contains("bloodmoon", StringComparison.OrdinalIgnoreCase) &&
        component.Contains("StunlockFogVolumeComponent", StringComparison.OrdinalIgnoreCase);
}
