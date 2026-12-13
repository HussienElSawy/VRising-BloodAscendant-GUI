namespace HarmonyLib
{
    internal sealed class HarmonyException : Exception { }
    internal sealed class HarmonyMethod
    {
        internal HarmonyMethod(System.Reflection.MethodInfo method) { }
    }
    internal sealed class Harmony
    {
        internal static bool FailPatch;
        internal Harmony(string id) { }
        internal void Patch(System.Reflection.MethodInfo method, HarmonyMethod prefix, HarmonyMethod? finalizer)
        {
            if (FailPatch) throw new InvalidOperationException("Injected hook installation failure.");
        }
        internal void UnpatchSelf() { }
    }
}

namespace Il2CppInterop.Runtime
{
    internal sealed class Il2CppException : Exception { }
}

namespace BepInEx.Unity.IL2CPP
{
    internal sealed class IL2CPPChainloader
    {
        internal static IL2CPPChainloader Instance { get; } = new();
        internal Dictionary<string, TestPlugin> Plugins { get; } = new();
    }

    internal sealed record TestPlugin(TestMetadata Metadata);
    internal sealed record TestMetadata(string Name, string GUID);
}

namespace UnityEngine
{
    internal class Object
    {
        internal static Object[] Loaded = Array.Empty<Object>();
        internal string name = "";
        internal T? TryCast<T>() where T : class => this as T;
        internal Type GetIl2CppType() => GetType();
        public static implicit operator bool(Object value) => value is not null;
        internal static T[] FindObjectsOfType<T>() where T : Object => Loaded.OfType<T>().ToArray();
    }

    internal readonly record struct Color(float r, float g, float b, float a)
    {
        internal static Color clear => new(0, 0, 0, 0);
        internal static Color white => new(1, 1, 1, 1);
    }

    internal static class Time { internal static float realtimeSinceStartup; }
    internal static class RenderSettings { internal static Color ambientLight; }
    internal static class Resources
    {
        internal static T[] FindObjectsOfTypeAll<T>() where T : Object => Object.FindObjectsOfType<T>();
    }

    internal sealed class Shader : Object
    {
        private static readonly Dictionary<string, int> Ids = new();
        internal static readonly Dictionary<int, Color> Globals = new();
        internal static int PropertyToID(string name)
        {
            if (!Ids.TryGetValue(name, out int id)) Ids.Add(name, id = Ids.Count + 1);
            return id;
        }
        internal static void SetGlobalColor(string name, Color value) => SetGlobalColor(PropertyToID(name), value);
        internal static void SetGlobalColor(int id, Color value) => Globals[id] = value;
    }

    internal sealed class Material : Object
    {
        internal Shader shader = new();
        internal readonly Dictionary<int, Color> Properties = new();
        internal bool FailWrites;
        internal bool HasProperty(int id) => Properties.ContainsKey(id);
        internal Color GetColor(int id) => Properties[id];
        internal void SetColor(string name, Color value) => SetColor(Shader.PropertyToID(name), value);
        internal void SetColor(int id, Color value)
        {
            if (FailWrites) throw new InvalidOperationException("Injected material write failure.");
            Properties[id] = value;
        }
    }
}

namespace UnityEngine.Rendering
{
    internal class VolumeComponent : UnityEngine.Object { internal bool active = true; }
    internal sealed class Parameter<T> { internal T value; internal Parameter(T initial) => value = initial; }
    internal sealed class VolumeProfile : UnityEngine.Object { internal List<VolumeComponent> components = new(); }
    internal sealed class Volume : UnityEngine.Object
    {
        internal VolumeProfile sharedProfile = new();
        internal float weight = 1, priority;
        internal bool enabled = true, isGlobal = true;
    }
}

namespace UnityEngine.Rendering.HighDefinition
{
    internal sealed class ColorAdjustments : UnityEngine.Rendering.VolumeComponent
    {
        internal UnityEngine.Rendering.Parameter<UnityEngine.Color> colorFilter = new(UnityEngine.Color.white);
        internal UnityEngine.Rendering.Parameter<float> postExposure = new(0);
    }
    internal sealed class SplitToning : UnityEngine.Rendering.VolumeComponent
    {
        internal UnityEngine.Rendering.Parameter<UnityEngine.Color> shadows = new(UnityEngine.Color.white);
        internal UnityEngine.Rendering.Parameter<UnityEngine.Color> highlights = new(UnityEngine.Color.white);
    }
    internal sealed class WhiteBalance : UnityEngine.Rendering.VolumeComponent
    {
        internal UnityEngine.Rendering.Parameter<float> temperature = new(7), tint = new(3);
    }
    internal sealed class StunlockFogVolumeComponent : UnityEngine.Rendering.VolumeComponent { }
}

namespace UnityEngine.SceneManagement
{
    internal readonly record struct Scene(int handle);
    internal static class SceneManager
    {
        internal static int Handle = 1;
        internal static Scene GetActiveScene() => new(Handle);
    }
}
