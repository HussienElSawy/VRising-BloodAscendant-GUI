using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Stunlock.Core;
using Unity.Entities;
using UnityEngine;

namespace BloodAscendant.Client.UI;

// Calls the client UI asset streaming system through IL2CPP metadata. The generated managed wrapper for
// UIAssetSubSceneLoader_ClientWorld derives from AssetSubSceneStreamingHandler<Singleton>, and Singleton
// embeds InternalSingleton<Singleton>; CoreCLR rejects that self-referential struct, so no managed code may
// name those types. The loader's own MarkUsedThisFrame(AssetGuid) and TryGetAsset<Sprite>(AssetGuid, out)
// are invoked natively instead, exactly as the game's UI requests and keeps streamed sprites alive.
internal sealed unsafe class NativePortraitLoader
{
    internal enum BindResult
    {
        Bound,
        NotReady,
        Unsupported
    }

    private readonly ComponentSystemBase _system;
    private readonly IntPtr _markUsed;
    private readonly IntPtr _tryGetSprite;

    private NativePortraitLoader(ComponentSystemBase system, IntPtr markUsed, IntPtr tryGetSprite)
    {
        _system = system;
        _markUsed = markUsed;
        _tryGetSprite = tryGetSprite;
    }

    internal static BindResult TryBind(World world, out NativePortraitLoader? loader, out string detail)
    {
        loader = null;
        IntPtr loaderClass = IL2CPP.GetIl2CppClass("ProjectM.dll", "ProjectM", "UIAssetSubSceneLoader_ClientWorld");
        if (loaderClass == IntPtr.Zero)
        {
            detail = "the UI asset loader class is not present in this game build";
            return BindResult.Unsupported;
        }

        uint alignment = 0;
        int nativeGuidSize = IL2CPP.il2cpp_class_value_size(Il2CppClassPointerStore<AssetGuid>.NativeClassPtr, ref alignment);
        if (nativeGuidSize != sizeof(AssetGuid))
        {
            detail = $"AssetGuid is {nativeGuidSize} native bytes but {sizeof(AssetGuid)} managed bytes";
            return BindResult.Unsupported;
        }

        IntPtr markUsed = FindMethod(loaderClass, "MarkUsedThisFrame", 1, out _);
        IntPtr tryGet = FindMethod(loaderClass, "TryGetAsset", 2, out IntPtr declaringClass);
        if (markUsed == IntPtr.Zero || tryGet == IntPtr.Zero || !IL2CPP.il2cpp_method_is_generic(tryGet))
        {
            detail = "the UI asset loader no longer exposes MarkUsedThisFrame(AssetGuid) and TryGetAsset<T>(AssetGuid, out T)";
            return BindResult.Unsupported;
        }

        ComponentSystemBase? system = world.GetExistingSystemManaged(Il2CppType.TypeFromPointer(loaderClass));
        if (system == null)
        {
            detail = "the UI asset loader system has not been created yet";
            return BindResult.NotReady;
        }

        var definition = new Il2CppSystem.Reflection.MethodInfo(IL2CPP.il2cpp_method_get_object(tryGet, declaringClass));
        Il2CppSystem.Reflection.MethodInfo inflated = definition.MakeGenericMethod(
            new Il2CppReferenceArray<Il2CppSystem.Type>(new[] { Il2CppType.Of<Sprite>() }));
        IntPtr tryGetSprite = IL2CPP.il2cpp_method_get_from_reflection(IL2CPP.Il2CppObjectBaseToPtrNotNull(inflated));
        if (tryGetSprite == IntPtr.Zero)
        {
            detail = "TryGetAsset<Sprite> could not be instantiated";
            return BindResult.Unsupported;
        }

        loader = new NativePortraitLoader(system, markUsed, tryGetSprite);
        detail = "bound";
        return BindResult.Bound;
    }

    internal bool IsAlive(World world) => world.IsCreated && _system.Pointer != IntPtr.Zero;

    // Requests the sprite for this frame and returns its native object pointer once streaming finished.
    internal IntPtr Request(AssetGuid asset)
    {
        AssetGuid guid = asset;
        IntPtr sprite = IntPtr.Zero;
        void** arguments = stackalloc void*[2];
        arguments[0] = &guid;
        Invoke(_markUsed, arguments);
        arguments[1] = &sprite;
        IntPtr boxed = Invoke(_tryGetSprite, arguments);
        if (boxed == IntPtr.Zero) throw new InvalidOperationException("TryGetAsset<Sprite> returned no result.");
        return *(bool*)IL2CPP.il2cpp_object_unbox(boxed) ? sprite : IntPtr.Zero;
    }

    private IntPtr Invoke(IntPtr method, void** arguments)
    {
        IntPtr exception = IntPtr.Zero;
        IntPtr result = IL2CPP.il2cpp_runtime_invoke(method, _system.Pointer, arguments, ref exception);
        Il2CppInterop.Runtime.Il2CppException.RaiseExceptionIfNecessary(exception);
        return result;
    }

    private static IntPtr FindMethod(IntPtr type, string name, int parameters, out IntPtr declaringClass)
    {
        for (IntPtr current = type; current != IntPtr.Zero; current = IL2CPP.il2cpp_class_get_parent(current))
        {
            IntPtr method = IL2CPP.il2cpp_class_get_method_from_name(current, name, parameters);
            if (method == IntPtr.Zero) continue;
            declaringClass = IL2CPP.il2cpp_method_get_class(method);
            return method;
        }
        declaringClass = IntPtr.Zero;
        return IntPtr.Zero;
    }
}