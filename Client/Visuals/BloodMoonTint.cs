using HarmonyLib;
using BepInEx.Unity.IL2CPP;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace BloodAscendant.Client.Visuals;

// Adapted from HussienElSawy/VRising-NoBloodMoonTint, source 40831421a3ac5df029c6200c7498b88c83aa923d.
internal static class BloodMoonTint
{
    private static readonly List<Volume> Volumes = new();
    private static readonly List<Material> Materials = new();
    private static readonly Dictionary<Volume, (float Weight, bool Enabled, float Priority)> SavedVolumes = new();
    private static readonly Dictionary<ColorAdjustments, (Color? Filter, float? Exposure)> Colors = new();
    private static readonly Dictionary<SplitToning, (Color Shadows, Color Highlights)> Splits = new();
    private static readonly Dictionary<WhiteBalance, (float Temperature, float Tint)> Whites = new();
    private static readonly Dictionary<VolumeComponent, bool> Fogs = new();
    private static readonly Dictionary<(Material Material, int Property), Color> MaterialColors = new();
    private static readonly Dictionary<int, Color> GlobalColors = new();
    private static readonly string[] ForegroundProperties = { "_ForegroundColor", "_TintColor", "_OverlayColor" };
    [ThreadStatic] private static int _materialStringDepth;
    private static Color? _ambient;
    private static int _ambientScene;
    private static float _nextScan, _nextRestore;
    private static bool _running, _writing;
    private static string? _error;
    private static string? _installationError;
    private static Harmony? _harmony;

    internal static string? Error => _installationError ?? _error;
    private static bool Intercept => _running && !_writing;

    internal static void Install()
    {
        _installationError = null;
        _harmony = new Harmony("com.brainiac.bloodascendant.client.nobloodmoontint");
        try
        {
            Patch(typeof(Shader), nameof(Shader.SetGlobalColor), typeof(string), typeof(GlobalColorPatch));
            Patch(typeof(Material), nameof(Material.SetColor), typeof(string), typeof(MaterialColorPatch));
            Patch(typeof(Material), nameof(Material.SetColor), typeof(int), typeof(MaterialColorIdPatch));
        }
        catch (Exception exception) when (IsPatchFailure(exception))
        {
            _installationError = "No BloodMoon Tint could not load its shader hooks. See the client log and restart.";
            Plugin.Instance.Log.LogError($"{_installationError}\n{exception}");
            try { Uninstall(); }
            catch (Exception cleanup) when (IsPatchFailure(cleanup))
            {
                Plugin.Instance.Log.LogError($"Could not remove partial NoBloodMoonTint hooks; rendering remains disabled: {cleanup}");
            }
        }
    }

    private static void Patch(Type target, string methodName, Type propertyType, Type handler)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        MethodInfo method = target.GetMethod(methodName, flags, null, new[] { propertyType, typeof(Color) }, null)
            ?? throw new MissingMethodException(target.FullName, methodName);
        MethodInfo prefix = handler.GetMethod("Prefix", flags) ?? throw new MissingMethodException(handler.FullName, "Prefix");
        MethodInfo? finalizer = handler.GetMethod("Finalizer", flags);
        _harmony!.Patch(method, prefix: new HarmonyMethod(prefix),
            finalizer: finalizer is null ? null : new HarmonyMethod(finalizer));
    }

    internal static void Uninstall()
    {
        _harmony?.UnpatchSelf();
        _harmony = null;
    }

    internal static void PreferenceChanged()
    {
        _error = null;
        _nextScan = _nextRestore = 0;
    }

    internal static void Update(bool gameReady)
    {
        if (!gameReady || !Plugin.Instance.RemoveBloodMoonTint || Error is not null)
        {
            _running = false;
            if (Time.realtimeSinceStartup >= _nextRestore)
            {
                Restore();
                _nextRestore = Time.realtimeSinceStartup + 2;
            }
            return;
        }
        try
        {
            _running = true;
            _writing = true;
            if (Time.realtimeSinceStartup >= _nextScan)
            {
                _nextScan = Time.realtimeSinceStartup + 2;
                if (IL2CPPChainloader.Instance.Plugins.Values.Any(plugin =>
                    plugin.Metadata.Name.Replace(" ", "").Contains("NoBloodMoonTint", StringComparison.OrdinalIgnoreCase) ||
                    plugin.Metadata.GUID.Contains("NoBloodMoonTint", StringComparison.OrdinalIgnoreCase)))
                {
                    Restore();
                    _error = "Standalone No BloodMoon Tint detected. Remove its plugin and restart to use this switch.";
                    Plugin.Instance.Log.LogError(_error);
                    return;
                }
                Scan();
            }
            foreach (Volume volume in Volumes)
            {
                if (volume == null || volume.sharedProfile == null) continue;
                if (!SavedVolumes.TryGetValue(volume, out var saved))
                {
                    saved = (volume.weight, volume.enabled, volume.priority);
                }
                bool baseline = Math.Abs(saved.Priority) < 0.001f;
                bool mood = volume.isGlobal && saved.Priority >= 9.5f;
                if (!baseline && !mood) continue;
                SavedVolumes.TryAdd(volume, saved);
                volume.enabled = baseline;
                volume.weight = baseline ? 1 : 0;
                if (mood) volume.priority = 10;
                foreach (VolumeComponent component in volume.sharedProfile.components)
                    Apply(component, volume.sharedProfile.name, baseline, mood);
            }
            foreach (Material material in Materials)
            {
                if (material == null || material.shader == null) continue;
                if (material.shader.name.Equals("Hidden/Shader/CustomVignette", StringComparison.OrdinalIgnoreCase))
                    Clear(material, Shader.PropertyToID("_ColorTint"));
                else
                    foreach (string property in ForegroundProperties)
                        Clear(material, Shader.PropertyToID(property));
            }
            int scene = SceneManager.GetActiveScene().handle;
            if (_ambientScene != scene) _ambient = null;
            _ambientScene = scene;
            Color ambient = RenderSettings.ambientLight;
            if (BloodMoonTintRules.IsWarm(ambient.r, ambient.g))
            {
                _ambient ??= ambient;
                RenderSettings.ambientLight = new Color(ambient.g, ambient.g, ambient.g, ambient.a);
            }
        }
        catch (Exception exception) when (IsNativeFailure(exception))
        {
            Fail(exception);
            Restore();
        }
        finally { _writing = false; }
    }

    private static void Scan()
    {
        Volumes.Clear();
        foreach (Volume volume in UnityEngine.Object.FindObjectsOfType<Volume>())
        {
            if (volume == null || volume.sharedProfile == null) continue;
            // Audio-only profiles must not be disabled by an always-on visual preference.
            foreach (VolumeComponent component in volume.sharedProfile.components)
                if (component != null &&
                    (component.TryCast<ColorAdjustments>() != null || component.TryCast<SplitToning>() != null ||
                     component.TryCast<WhiteBalance>() != null ||
                     BloodMoonTintRules.IsBloodMoonFog(volume.sharedProfile.name, component.GetIl2CppType().Name)))
                {
                    Volumes.Add(volume);
                    break;
                }
        }
        Materials.Clear();
        foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
            if (material != null && material.shader != null &&
                (material.shader.name.Equals("Hidden/Shader/CustomVignette", StringComparison.OrdinalIgnoreCase) ||
                 material.shader.name.Equals("Hidden/Shader/DarkForeground", StringComparison.OrdinalIgnoreCase)))
                Materials.Add(material);
        Prune(SavedVolumes);
        Prune(Colors);
        Prune(Splits);
        Prune(Whites);
        Prune(Fogs);
        foreach (var key in MaterialColors.Keys.Where(key => key.Material == null).ToArray())
            MaterialColors.Remove(key);
    }

    private static void Apply(VolumeComponent component, string profile, bool baseline, bool mood)
    {
        if (component == null) return;
        if (mood && BloodMoonTintRules.IsBloodMoonFog(profile, component.GetIl2CppType().Name))
        {
            Fogs.TryAdd(component, component.active);
            component.active = false;
        }
        ColorAdjustments? color = component.TryCast<ColorAdjustments>();
        if (color != null)
        {
            Colors.TryGetValue(color, out var saved);
            if (baseline)
                saved.Exposure ??= color.postExposure.value;
            if (mood)
                saved.Filter ??= color.colorFilter.value;
            Colors[color] = saved;
            if (baseline) color.postExposure.value = saved.Exposure!.Value + 0.5f;
            if (mood) color.colorFilter.value = Color.white;
        }
        if (!mood) return;
        SplitToning? split = component.TryCast<SplitToning>();
        if (split != null)
        {
            Splits.TryAdd(split, (split.shadows.value, split.highlights.value));
            split.shadows.value = split.highlights.value = new Color(0.5f, 0.5f, 0.5f, 0);
        }
        WhiteBalance? white = component.TryCast<WhiteBalance>();
        if (white != null)
        {
            Whites.TryAdd(white, (white.temperature.value, white.tint.value));
            white.temperature.value = white.tint.value = 0;
        }
    }

    private static void Clear(Material material, int property)
    {
        if (!material.HasProperty(property)) return;
        MaterialColors.TryAdd((material, property), material.GetColor(property));
        material.SetColor(property, Color.clear);
    }

    internal static bool Restore()
    {
        _running = false;
        _writing = true;
        var failures = new List<Exception>();
        try
        {
            Restore(SavedVolumes, (volume, state) =>
            {
                volume.weight = state.Weight;
                volume.enabled = state.Enabled;
                volume.priority = state.Priority;
            }, failures);
            Restore(Colors, (color, state) =>
            {
                if (state.Filter is Color filter) color.colorFilter.value = filter;
                if (state.Exposure is float exposure) color.postExposure.value = exposure;
            }, failures);
            Restore(Splits, (split, state) => { split.shadows.value = state.Shadows; split.highlights.value = state.Highlights; }, failures);
            Restore(Whites, (white, state) => { white.temperature.value = state.Temperature; white.tint.value = state.Tint; }, failures);
            Restore(Fogs, (fog, active) => fog.active = active, failures);
            foreach (var pair in MaterialColors.ToArray())
                Attempt(() =>
                {
                    if (pair.Key.Material != null && pair.Key.Material.HasProperty(pair.Key.Property))
                        pair.Key.Material.SetColor(pair.Key.Property, pair.Value);
                    MaterialColors.Remove(pair.Key);
                }, failures);
            foreach (var pair in GlobalColors.ToArray())
                Attempt(() => { Shader.SetGlobalColor(pair.Key, pair.Value); GlobalColors.Remove(pair.Key); }, failures);
            if (_ambient is Color ambient)
                Attempt(() =>
                {
                    if (_ambientScene == SceneManager.GetActiveScene().handle) RenderSettings.ambientLight = ambient;
                    _ambient = null;
                }, failures);
            Volumes.Clear();
            Materials.Clear();
            _nextScan = 0;
        }
        finally { _writing = false; }
        if (failures.Count == 0) return true;
        Fail(new AggregateException("Blood moon tint restoration failed; retained snapshots will be retried.", failures));
        return false;
    }

    private static void Restore<T, TState>(Dictionary<T, TState> states, Action<T, TState> restore,
        List<Exception> failures) where T : UnityEngine.Object
    {
        foreach (var pair in states.ToArray())
            Attempt(() =>
            {
                if (pair.Key) restore(pair.Key, pair.Value);
                states.Remove(pair.Key);
            }, failures);
    }

    private static void Prune<T, TState>(Dictionary<T, TState> states) where T : UnityEngine.Object
    {
        foreach (T key in states.Keys.ToArray())
            if (!key) states.Remove(key);
    }

    private static void Attempt(Action restore, List<Exception> failures)
    {
        try { restore(); }
        catch (Exception exception) when (IsNativeFailure(exception)) { failures.Add(exception); }
    }

    private static bool IsNativeFailure(Exception exception) =>
        exception is InvalidOperationException or NullReferenceException or Il2CppInterop.Runtime.Il2CppException;

    private static bool IsPatchFailure(Exception exception) =>
        exception is HarmonyException or MissingMethodException or NotSupportedException or
            ArgumentException or TargetInvocationException or TypeLoadException || IsNativeFailure(exception);

    private static void Fail(Exception exception)
    {
        _running = false;
        if (_error is null) Plugin.Instance.Log.LogError($"NoBloodMoonTint: {exception}");
        _error = "Visual effect unavailable. See the client log; switch OFF then ON to retry.";
    }

    private static class GlobalColorPatch
    {
        private static bool Prefix(string __0, Color __1)
        {
            if (!Intercept) return true;
            try
            {
                int id = Shader.PropertyToID(__0);
                bool suppress = BloodMoonTintRules.IsRed(__1.r, __1.g, __1.b, __1.a) &&
                    BloodMoonTintRules.IsMoonContext(__0, "", "");
                if (suppress || GlobalColors.ContainsKey(id)) GlobalColors[id] = __1;
                return !suppress;
            }
            catch (Exception exception) when (IsNativeFailure(exception)) { Fail(exception); }
            return true;
        }
    }

    private static class MaterialColorPatch
    {
        private static void Prefix(Material __instance, string __0, ref Color __1, out bool __state)
        {
            __state = false;
            if (!Intercept || __instance == null) return;
            __state = true;
            _materialStringDepth++;
            try
            {
                string shader = __instance.shader != null ? __instance.shader.name : "";
                int id = Shader.PropertyToID(__0);
                bool suppress = BloodMoonTintRules.IsDarkForeground(__0, __instance.name, shader) ||
                    (BloodMoonTintRules.IsRed(__1.r, __1.g, __1.b, __1.a) &&
                     BloodMoonTintRules.IsMoonContext(__0, __instance.name, shader));
                if (suppress || MaterialColors.ContainsKey((__instance, id))) MaterialColors[(__instance, id)] = __1;
                if (suppress) __1 = Color.clear;
            }
            catch (Exception exception) when (IsNativeFailure(exception)) { Fail(exception); }
        }

        private static void Finalizer(bool __state)
        {
            if (__state) _materialStringDepth--;
        }
    }

    private static class MaterialColorIdPatch
    {
        private static void Prefix(Material __instance, int __0, ref Color __1)
        {
            if (!Intercept || _materialStringDepth > 0 || __instance == null) return;
            try
            {
                string shader = __instance.shader != null ? __instance.shader.name : "";
                bool suppress = BloodMoonTintRules.IsRed(__1.r, __1.g, __1.b, __1.a) &&
                    BloodMoonTintRules.IsDarkForeground(null, __instance.name, shader);
                if (suppress || MaterialColors.ContainsKey((__instance, __0))) MaterialColors[(__instance, __0)] = __1;
                if (suppress) __1 = Color.clear;
            }
            catch (Exception exception) when (IsNativeFailure(exception)) { Fail(exception); }
        }
    }
}
