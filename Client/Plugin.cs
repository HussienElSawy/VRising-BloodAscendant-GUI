using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using BloodAscendant.Client.UI;
using BloodAscendant.Client.Visuals;
using HarmonyLib;
using System.Reflection;
using UnityEngine;

namespace BloodAscendant.Client;

[BepInPlugin("com.brainiac.bloodascendant.client", "Blood Ascendant Client", "0.2.46")]
internal sealed class Plugin : BasePlugin
{
    private Harmony? _harmony;
    private ConfigEntry<bool>? _removeBloodMoonTint;
    internal static Plugin Instance { get; private set; } = null!;
    internal bool EnableCredentialHandshake { get; private set; }
    internal bool RemoveBloodMoonTint => _removeBloodMoonTint?.Value ?? false;

    public override void Load()
    {
        Instance = this;
        if (!string.Equals(Application.productName, "VRising", StringComparison.OrdinalIgnoreCase))
        {
            Log.LogWarning($"Client plugin skipped in {Application.productName}.");
            return;
        }

        EnableCredentialHandshake = Config.Bind("Networking", "EnableExperimentalCredentialHandshake", false,
            "Enable experimental server credential challenges; reconnect and delivery safety require in-game verification.").Value;
        _removeBloodMoonTint = Config.Bind("Visuals", "NoBloodMoonTint", true,
            "Automatically remove blood moon tint in game. Change this in Ascendant > Settings. Disable the standalone NoBloodMoonTint plugin.");
        _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), "com.brainiac.bloodascendant.client");
        BloodMoonTint.Install();
        AddComponent<ClientTicker>();
        Log.LogInfo("Blood Ascendant client loaded. Server-backed features require compatible experimental synchronization.");
    }

    public override bool Unload()
    {
        if (!BloodMoonTint.Restore()) return false;
        BloodMoonTint.Uninstall();
        _harmony?.UnpatchSelf();
        ClientLifecycle.Reset();
        return true;
    }

    internal bool TrySetBloodMoonTint(bool enabled, out string? error)
    {
        if (_removeBloodMoonTint is null) throw new InvalidOperationException("Client settings are not initialized.");
        bool previous = _removeBloodMoonTint.Value;
        bool autoSave = Config.SaveOnConfigSet;
        Config.SaveOnConfigSet = false;
        try
        {
            _removeBloodMoonTint.Value = enabled;
            Config.Save();
            BloodMoonTint.PreferenceChanged();
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _removeBloodMoonTint.Value = previous;
            Log.LogError($"Could not save NoBloodMoonTint preference: {exception}");
            error = "Could not save this setting. Your previous choice is unchanged; check the client log.";
            return false;
        }
        finally { Config.SaveOnConfigSet = autoSave; }
    }
}
