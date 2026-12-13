using ProjectM;
using Stunlock.Core;
using Stunlock.Localization;
using Unity.Entities;
using UnityEngine;

namespace BloodAscendant.Client.UI;

internal static class CollectionVisuals
{
    private sealed record Metadata(string Name, AssetGuid Portrait);
    private static readonly Dictionary<int, Metadata> Cache = new();
    private static readonly Dictionary<int, float> RetryAfter = new();
    private static readonly Dictionary<int, float> FailureUntil = new();
    private static readonly Dictionary<int, (IntPtr Pointer, Sprite Sprite)> Sprites = new();
    private static readonly HashSet<int> Warned = new();
    private static readonly PortraitLoaderGate Gate = new();
    private static readonly PortraitWaits Waits = new();
    private static NativePortraitLoader? _loader;
    private static bool _loaderReported;
    private static World? _world;
    private static int _languageVersion = -1;

    internal static void SetWorld(World world) => _world = world;

    internal static (string Name, Sprite? Portrait, PortraitStatus Status) Resolve(int prefabId)
    {
        string fallback = $"V Blood {prefabId}";
        World? world = _world;
        if (world is null || !world.IsCreated) return (fallback, null, PortraitStatus.Loading);
        if (_languageVersion != Localization.Version)
        {
            Cache.Clear();
            RetryAfter.Clear();
            FailureUntil.Clear();
            Warned.Clear();
            Waits.Clear();
            _languageVersion = Localization.Version;
        }

        Cache.TryGetValue(prefabId, out Metadata? metadata);
        float now = Time.realtimeSinceStartup;
        try
        {
            if (FailureUntil.TryGetValue(prefabId, out float failedUntil) && now < failedUntil)
                return (metadata?.Name ?? fallback, null, PortraitStatus.Unavailable);
            if (metadata is null || (RetryAfter.TryGetValue(prefabId, out float retry) && now >= retry))
            {
                if (metadata is null && RetryAfter.TryGetValue(prefabId, out retry) && now < retry)
                    return (fallback, null, PortraitStatus.Loading);
                RetryAfter[prefabId] = now + 5;
                GameDataSystem? gameData = world.GetExistingSystemManaged<GameDataSystem>();
                ManagedDataRegistry? registry = gameData?.ManagedDataRegistry;
                if (registry is null || !Localization.Initialized)
                {
                    if (Warned.Add(prefabId))
                        Plugin.Instance.Log.LogWarning($"Game data or localization is not ready for V Blood {prefabId}.");
                    return (fallback, null, PortraitStatus.Loading);
                }
                var guid = new PrefabGUID(prefabId);
                bool hasName = registry.TryGetWithoutLogging<ManagedCharacterHUD>(guid, out var hud);
                bool hasPortrait = registry.TryGetWithoutLogging<VBloodPortraitData>(guid, out var portraitData);
                string? name = hasName ? Localization.Get(hud.Name, false) : null;
                AssetGuid portrait = hasPortrait ? portraitData.SmallStandard : AssetGuid.Empty;
                if (portrait.IsEmpty && hasPortrait) portrait = portraitData.LargeStandard;
                if (string.IsNullOrWhiteSpace(name) || portrait.IsEmpty)
                {
                    if (Warned.Add(prefabId))
                        Plugin.Instance.Log.LogWarning($"V Blood {prefabId} is missing localized name or portrait metadata.");
                }
                else
                {
                    RetryAfter.Remove(prefabId);
                    Warned.Remove(prefabId);
                }
                metadata = new Metadata(string.IsNullOrWhiteSpace(name) ? fallback : name, portrait);
                Cache[prefabId] = metadata;
            }
        }
        catch (Exception exception)
        {
            if (Warned.Add(prefabId))
                Plugin.Instance.Log.LogError($"Could not load V Blood {prefabId} name or portrait metadata: {exception}");
            FailureUntil[prefabId] = now + 5;
            return (metadata?.Name ?? fallback, null, PortraitStatus.Unavailable);
        }

        if (metadata.Portrait.IsEmpty) return (metadata.Name, null, PortraitStatus.Unavailable);
        Sprite? sprite = RequestPortrait(world, prefabId, metadata.Portrait, now);
        if (Gate.State == PortraitLoaderState.Unsupported) return (metadata.Name, null, PortraitStatus.Unavailable);
        PortraitStatus status = Waits.Observe(prefabId, now, sprite != null, out bool timedOut);
        if (timedOut)
            Plugin.Instance.Log.LogWarning(
                $"V Blood {prefabId} portrait did not stream within {PortraitWaits.TimeoutSeconds} seconds; still retrying.");
        return (metadata.Name, sprite, status);
    }

    private static Sprite? RequestPortrait(World world, int prefabId, AssetGuid asset, float now)
    {
        NativePortraitLoader? loader = Loader(world, now);
        if (loader is null) return null;
        IntPtr pointer;
        try
        {
            pointer = loader.Request(asset);
            Gate.Succeeded();
        }
        catch (Exception exception)
        {
            _loader = null;
            Gate.Failed(now);
            Plugin.Instance.Log.LogError(Gate.State == PortraitLoaderState.Unsupported
                ? $"V Blood portraits are disabled for this session after repeated loader failures: {exception}"
                : $"V Blood {prefabId} portrait request failed; retrying in {PortraitLoaderGate.FailureRetrySeconds} seconds: {exception}");
            return null;
        }

        if (pointer == IntPtr.Zero)
        {
            Sprites.Remove(prefabId);
            return null;
        }
        if (Sprites.TryGetValue(prefabId, out var cached) && cached.Pointer == pointer && cached.Sprite != null)
            return cached.Sprite;
        var sprite = new Sprite(pointer);
        Sprites[prefabId] = (pointer, sprite);
        return sprite;
    }

    private static NativePortraitLoader? Loader(World world, float now)
    {
        if (_loader != null && Gate.State == PortraitLoaderState.Ready && _loader.IsAlive(world)) return _loader;
        if (_loader != null)
        {
            _loader = null;
            Sprites.Clear();
            Gate.Failed(now);
        }
        if (!Gate.ShouldBind(now)) return null;
        NativePortraitLoader.BindResult result;
        string detail;
        try
        {
            result = NativePortraitLoader.TryBind(world, out _loader, out detail);
        }
        catch (Exception exception)
        {
            result = NativePortraitLoader.BindResult.Unsupported;
            detail = exception.ToString();
        }

        switch (result)
        {
            case NativePortraitLoader.BindResult.Bound:
                Gate.Bound();
                _loaderReported = false;
                Plugin.Instance.Log.LogInfo("V Blood portrait loader bound to the client UI asset streaming system.");
                return _loader;
            case NativePortraitLoader.BindResult.NotReady:
                Gate.NotReady(now);
                if (!_loaderReported) Plugin.Instance.Log.LogInfo($"V Blood portraits are waiting: {detail}.");
                _loaderReported = true;
                return null;
            default:
                _loader = null;
                Gate.Unsupported();
                Plugin.Instance.Log.LogError($"V Blood portraits are unavailable in this game build: {detail}");
                return null;
        }
    }

    internal static void Reset()
    {
        _world = null;
        _loader = null;
        _loaderReported = false;
        Gate.Reset();
        Waits.Clear();
        Cache.Clear();
        RetryAfter.Clear();
        FailureUntil.Clear();
        Sprites.Clear();
        Warned.Clear();
        _languageVersion = -1;
    }
}