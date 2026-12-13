using HarmonyLib;
using BloodAscendant.Client.Visuals;
using ProjectM;
using ProjectM.UI;
using Stunlock.Network;
using Unity.Entities;
using UnityEngine;

namespace BloodAscendant.Client.UI;

[HarmonyPatch]
internal static class ClientLifecycle
{
    private static readonly InterfaceHostState Host = new();
    private static bool _worldReady;
    private static bool _connected;
    private static bool _menuStateError;
    private static bool _tickError;
    private static bool _visualsError;
    private static World? _world;
    private static readonly LifecycleDiagnostics Diagnostics = new();
    internal static bool HasGameWorld => _connected && _worldReady && _world != null && _world.IsCreated;

    private static bool SameWorld(World first, World second) => first.Pointer == second.Pointer;

    private static string Describe(World world) => $"'{world.Name}' 0x{world.Pointer.ToInt64():X}";

    private static void Diagnose(string channel, string state)
    {
        string? message = Diagnostics.Transition(channel, state);
        if (message != null) Plugin.Instance.Log.LogInfo(message);
    }

    private static void BindWorld(World world)
    {
        if (_world != null && !SameWorld(_world, world))
        {
            Diagnose("world", $"switching from {Describe(_world)} to {Describe(world)}; interface reset");
            Reset();
        }
        else if (_world == null) Diagnose("world", $"bound to {Describe(world)}");
        _world = world;
        CredentialSync.SetWorld(world);
        CollectionSync.SetWorld(world);
        BoardSync.SetWorld(world);
        SigilSync.SetWorld(world);
        TeleportSync.SetWorld(world);
        ShardBossMenuSync.SetWorld(world);
        CollectionVisuals.SetWorld(world);
    }

    internal static bool AcceptChatWorld(World world)
    {
        if (!world.IsCreated) return false;
        if (_world == null) BindWorld(world);
        return _world != null && SameWorld(_world, world);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameDataManager), nameof(GameDataManager.OnUpdate))]
    private static void OnGameDataUpdate(GameDataManager __instance)
    {
        bool initialized = __instance.GameDataInitialized;
        bool created = __instance.World.IsCreated;
        Diagnose("game data", initialized && created ? "ready" : $"waiting (initialized={initialized}, world created={created})");
        if (initialized && created)
        {
            BindWorld(__instance.World);
            _worldReady = true;
            CollectionSync.Update();
            BoardSync.Update();
            SigilSync.Update();
            TeleportSync.Update();
            CredentialSync.Update();
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UICanvasSystem), nameof(UICanvasSystem.UpdateHideIfDisabled))]
    private static void OnCanvasUpdate(UICanvasSystem __instance, UICanvasBase canvas)
    {
        if (!_worldReady || _world == null)
        {
            Diagnose("canvas", "callback seen; waiting for game data");
            return;
        }
        bool sameWorld = SameWorld(_world, __instance.World);
        if (!sameWorld) Diagnose("canvas", $"ignoring callback from other world {Describe(__instance.World)}");
        else if (canvas == null) Diagnose("canvas", "callback without canvas");

        bool viewAlive = AscendantMenu.HasView;
        if (Host.Created && !viewAlive) Diagnose("interface", "views destroyed externally; rebuilding");
        if (Host.OnCanvas(_worldReady, sameWorld, canvas != null, viewAlive, Time.realtimeSinceStartup) !=
            InterfaceHostAction.Create) return;

        DestroyViews();
        try
        {
            AscendantMenu.Create(canvas!, _world);
            Host.Succeeded();
            Diagnose("canvas", $"bound to '{canvas!.name}' in {Describe(_world)}");
            Diagnose("interface", "created on overlay canvas");
        }
        catch (Exception exception)
        {
            DestroyViews();
            Host.Failed();
            Diagnose("interface", $"creation failed; retrying in {InterfaceHostState.RetrySeconds} seconds");
            Plugin.Instance.Log.LogError($"Could not create the Blood Ascendant interface: {exception}");
        }
    }

    internal static void Tick()
    {
        if (_world == null || !Host.ShouldTick(AscendantMenu.HasView)) return;
        try
        {
            if (!_world.IsCreated) return;
            try
            {
                HUDMenuType menu = HUDMenuManager.GetCurrentMenu(_world);
                AscendantMenu.Update(menu);
                Diagnose("menu", AscendantMenu.Describe(menu));
                _menuStateError = false;
            }
            catch (Exception exception)
            {
                AscendantMenu.Update(HUDMenuType.None);
                if (!_menuStateError)
                    Plugin.Instance.Log.LogWarning($"Could not determine the current game menu: {exception}");
                _menuStateError = true;
            }
            CollectionSync.Update();
            BoardSync.Update();
            SigilSync.Update();
            TeleportSync.Update();
            CredentialSync.Update();
            _tickError = false;
        }
        catch (Exception exception)
        {
            if (!_tickError) Plugin.Instance.Log.LogError($"Blood Ascendant interface update failed: {exception}");
            _tickError = true;
        }
        UpdateVisuals();
    }

    // Keep item artwork failures separate from network and progression updates.
    private static void UpdateVisuals()
    {
        try
        {
            if (_world == null || !_world.IsCreated) return;
            FamiliarCollectionPanel.UpdateVisuals();
            BoardPanel.UpdateSkillVisuals();
            _visualsError = false;
        }
        catch (Exception exception)
        {
            if (!_visualsError) Plugin.Instance.Log.LogError($"Blood Ascendant collection/board visuals failed: {exception}");
            _visualsError = true;
        }
    }
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnUpdate))]
    private static void OnClientUpdate(ClientBootstrapSystem __instance)
    {
        if (__instance.ConnectionStatus is not
            (ClientConnectState.Connected or ClientConnectState.ConnectedWaitingForLoad))
        {
            if (_world == null || SameWorld(_world, __instance.World)) _connected = false;
            return;
        }
        if (_world == null && __instance.World.IsCreated) BindWorld(__instance.World);
        if (_world != null && SameWorld(_world, __instance.World))
        {
            _connected = __instance.ConnectionStatus == ClientConnectState.Connected;
            CredentialSync.ConnectionEstablished();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnClientDisconnected))]
    private static void OnClientDisconnected(ClientBootstrapSystem __instance)
    {
        if (_world == null || SameWorld(_world, __instance.World)) Reset();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnDestroy))]
    private static void OnDisconnect(ClientBootstrapSystem __instance)
    {
        if (_world == null || SameWorld(_world, __instance.World)) Reset();
    }

    internal static void Reset()
    {
        BloodMoonTint.Restore();
        CredentialSync.Reset();
        CollectionSync.Reset();
        BoardSync.Reset();
        SigilSync.Reset();
        TeleportSync.Reset();
        ShardBossMenuPatch.Reset();
        ShardBossMenuSync.Reset();
        ServerAnnouncementPatch.Reset();
        CollectionVisuals.Reset();
        BoardSkillVisuals.Reset();
        FamiliarCollectionPanel.Reset();
        ProgressionPanel.Reset();
        BoardPanel.Reset();
        SigilPanel.Reset();
        AscendantMenu.Reset();
        if (_world != null) Diagnose("lifecycle", $"reset from {Describe(_world)}");
        Diagnostics.Clear("lifecycle");
        Diagnostics.Clear("canvas");
        Diagnostics.Clear("interface");
        Diagnostics.Clear("menu");
        Diagnostics.Clear("world");
        _world = null;
        _worldReady = false;
        _connected = false;
        _menuStateError = false;
        _tickError = false;
        _visualsError = false;
        Host.Reset();
    }

    private static void DestroyViews()
    {
        FamiliarCollectionPanel.DestroyView();
        ProgressionPanel.DestroyView();
        BoardPanel.DestroyView();
        SigilPanel.DestroyView();
        AscendantMenu.Reset();
    }
}
