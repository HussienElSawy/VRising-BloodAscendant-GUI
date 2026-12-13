using System.Reflection;
using BepInEx.Unity.IL2CPP;
using BloodAscendant.Client;
using BloodAscendant.Client.Visuals;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

internal static class BloodMoonTintChecks
{
    private static readonly Color Red = new(0.8f, 0.1f, 0.1f, 1);
    private static readonly Color Blue = new(0.1f, 0.2f, 0.8f, 1);

    internal static void Run()
    {
        RestoresDistinctProfilesAndDoesNotStack();
        DiscoversNewScenesAndRetainsFailedRestores();
        ShaderWritesRestoreLatestGameIntent();
        StandaloneConflict();
        HookInstallationFailure();
        Console.WriteLine("Blood moon tint lifecycle and restoration checks passed.");
    }

    private static void Reset(params UnityEngine.Object[] loaded)
    {
        Check(BloodMoonTint.Restore(), "previous test restores all snapshots");
        BloodMoonTint.PreferenceChanged();
        UnityEngine.Object.Loaded = loaded;
        Time.realtimeSinceStartup += 10;
        SceneManager.Handle = 1;
        RenderSettings.ambientLight = Color.white;
        Plugin.Instance.RemoveBloodMoonTint = true;
        IL2CPPChainloader.Instance.Plugins.Clear();
    }

    private static Volume Volume(float priority, params VolumeComponent[] components) => new()
    {
        priority = priority,
        weight = 0.6f,
        sharedProfile = new VolumeProfile { name = "BloodMoon Shared", components = components.ToList() }
    };

    private static void RestoresDistinctProfilesAndDoesNotStack()
    {
        var baselineColor = new ColorAdjustments();
        baselineColor.postExposure.value = 0.25f;
        var firstColor = new ColorAdjustments();
        firstColor.colorFilter.value = Red;
        var secondColor = new ColorAdjustments();
        secondColor.colorFilter.value = Blue;
        var split = new SplitToning();
        var white = new WhiteBalance();
        var fog = new StunlockFogVolumeComponent();
        var baseline = Volume(0, baselineColor);
        var first = Volume(11, firstColor, split, white, fog);
        var second = Volume(12, secondColor);
        var audioOnly = Volume(15, new VolumeComponent());
        var local = Volume(20, new ColorAdjustments());
        local.isGlobal = false;
        Reset(baseline, first, second, audioOnly, local);
        RenderSettings.ambientLight = Red;
        BloodMoonTint.Update(false);
        Check(first.enabled && baselineColor.postExposure.value == 0.25f, "main menu is untouched");
        BloodMoonTint.Update(true);
        BloodMoonTint.Update(true);
        Check(!first.enabled && !second.enabled && first.weight == 0 && !fog.active &&
            firstColor.colorFilter.value == Color.white && secondColor.colorFilter.value == Color.white &&
            white.temperature.value == 0 && split.shadows.value == new Color(0.5f, 0.5f, 0.5f, 0),
            "automatic in-game suppression covers grading, fog and mood volumes");
        Check(baselineColor.postExposure.value == 0.75f && baseline.weight == 1,
            "brightness lift does not accumulate across frames");
        Check(audioOnly.enabled && audioOnly.weight == 0.6f && local.enabled && local.priority == 20,
            "audio-only profiles and non-global mood volumes are untouched");
        Plugin.Instance.RemoveBloodMoonTint = false;
        BloodMoonTint.PreferenceChanged();
        BloodMoonTint.Update(true);
        Check(first.enabled && first.weight == 0.6f && first.priority == 11 && fog.active &&
            firstColor.colorFilter.value == Red && secondColor.colorFilter.value == Blue &&
            baselineColor.postExposure.value == 0.25f && white.temperature.value == 7 &&
            white.tint.value == 3 && split.shadows.value == Color.white && RenderSettings.ambientLight == Red,
            "OFF restores exact values even when distinct profiles share the same name");
    }

    private static void DiscoversNewScenesAndRetainsFailedRestores()
    {
        var material = new Material { shader = new Shader { name = "Hidden/Shader/CustomVignette" } };
        int tint = Shader.PropertyToID("_ColorTint");
        material.Properties[tint] = Red;
        Reset();
        BloodMoonTint.Update(true);
        UnityEngine.Object.Loaded = new UnityEngine.Object[] { material };
        Time.realtimeSinceStartup += 3;
        RenderSettings.ambientLight = Red;
        BloodMoonTint.Update(true);
        Check(material.GetColor(tint) == Color.clear, "late-loaded scene materials are discovered automatically");
        SceneManager.Handle++;
        RenderSettings.ambientLight = Blue;
        material.FailWrites = true;
        Check(!BloodMoonTint.Restore() && BloodMoonTint.Error is not null,
            "failed restoration is reported instead of discarded");
        Check(RenderSettings.ambientLight == Blue, "old ambient snapshots never overwrite a new active scene");
        material.FailWrites = false;
        Check(BloodMoonTint.Restore() && material.GetColor(tint) == Red,
            "retained material snapshots restore successfully on retry");
    }

    private static void ShaderWritesRestoreLatestGameIntent()
    {
        Reset();
        BloodMoonTint.Update(true);
        int global = Shader.PropertyToID("_BloodMoonTint");
        Shader.SetGlobalColor(global, Blue);
        object[] args = { "_BloodMoonTint", Red };
        Check(Invoke("GlobalColorPatch", "Prefix", args) is false && Shader.Globals[global] == Blue,
            "warm global writes are blocked without replacing unrelated shader lighting with black");
        args = new object[] { "_BloodMoonTint", Blue };
        Check(Invoke("GlobalColorPatch", "Prefix", args) is true, "non-red global game updates still run");
        Shader.SetGlobalColor(global, (Color)args[1]);

        var material = new Material { shader = new Shader { name = "Hidden/Shader/DarkForeground" } };
        int foreground = Shader.PropertyToID("_ForegroundColor");
        material.Properties[foreground] = Red;
        args = new object[] { material, "_ForegroundColor", Red, false };
        Invoke("MaterialColorPatch", "Prefix", args);
        object[] nested = { material, foreground, args[2] };
        Invoke("MaterialColorIdPatch", "Prefix", nested);
        material.SetColor(foreground, (Color)nested[2]);
        Invoke("MaterialColorPatch", "Finalizer", new[] { args[3] });
        Check(BloodMoonTint.Restore() && material.GetColor(foreground) == Red &&
            Shader.Globals[global] == Blue,
            "nested string/int calls preserve the original color and OFF restores the latest non-red game write");

        Reset();
        BloodMoonTint.Update(true);
        args = new object[] { material, foreground, Red };
        Invoke("MaterialColorIdPatch", "Prefix", args);
        Check((Color)args[2] == Color.clear, "direct integer-property foreground writes are suppressed");
        args = new object[] { material, foreground, Blue };
        Invoke("MaterialColorIdPatch", "Prefix", args);
        material.SetColor(foreground, (Color)args[2]);
        Check(BloodMoonTint.Restore() && material.GetColor(foreground) == Blue,
            "integer-property writes also retain the game's latest unsuppressed color");
        Check(!BloodMoonTintRules.IsRed(1, 0, 0, 0) &&
            !BloodMoonTintRules.IsMoonContext("_SkinColor", "Character", "CharacterSurface") &&
            !BloodMoonTintRules.IsBloodMoonFog("NormalNight", "StunlockFogVolumeComponent"),
            "transparent and unrelated rendering values are not mistaken for blood moon targets");
    }

    private static void StandaloneConflict()
    {
        var volume = Volume(10, new ColorAdjustments());
        Reset(volume);
        IL2CPPChainloader.Instance.Plugins.Add("standalone", new TestPlugin(new TestMetadata("No Blood Moon Tint", "example")));
        BloodMoonTint.Update(true);
        Check(volume.enabled && BloodMoonTint.Error?.Contains("Standalone") == true,
            "the integrated renderer refuses to compete with the standalone plugin");
        IL2CPPChainloader.Instance.Plugins.Clear();
        BloodMoonTint.PreferenceChanged();
        BloodMoonTint.Update(true);
        Check(!volume.enabled && BloodMoonTint.Restore(), "suppression can resume after resolving the conflict");
    }

    private static void HookInstallationFailure()
    {
        var volume = Volume(10, new ColorAdjustments());
        Reset(volume);
        HarmonyLib.Harmony.FailPatch = true;
        BloodMoonTint.Install();
        BloodMoonTint.PreferenceChanged();
        BloodMoonTint.Update(true);
        Check(volume.enabled && BloodMoonTint.Error?.Contains("shader hooks") == true,
            "hook failures remain explicit and block partial rendering even after toggling the setting");
        HarmonyLib.Harmony.FailPatch = false;
        BloodMoonTint.Install();
        BloodMoonTint.Uninstall();
    }

    private static object? Invoke(string type, string method, object[] arguments) =>
        typeof(BloodMoonTint).GetNestedType(type, BindingFlags.NonPublic)!
            .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, arguments);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Blood moon tint: " + message);
    }
}
