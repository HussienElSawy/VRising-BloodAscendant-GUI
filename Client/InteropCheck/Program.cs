using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

// Loads the built plugin against installed interop, rejects native patches with by-reference
// IL2CPP object arguments, and JIT-compiles every method without running it.
// A compile-time reference package can describe types that the installed
// interop cannot load at runtime (for example self-referential generic structs), which only surface as
// TypeLoadException when the game first JITs the calling method.
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: InteropCheck <BloodAscendant.Client.dll> <game>\\BepInEx");
    return 2;
}

string plugin = Path.GetFullPath(args[0]);
string bepinex = Path.GetFullPath(args[1]);
var probe = new[] { Path.GetDirectoryName(plugin)!, Path.Combine(bepinex, "interop"), Path.Combine(bepinex, "core") };
var context = new InteropContext(probe);
Assembly assembly = context.LoadFromAssemblyPath(plugin);

var failures = new List<string>();
Type[] types;
try { types = assembly.GetTypes(); }
catch (ReflectionTypeLoadException exception)
{
    foreach (Exception? loader in exception.LoaderExceptions)
        failures.Add($"type load: {loader?.Message}");
    types = exception.Types.Where(type => type is not null).ToArray()!;
}

int prepared = 0;
const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
foreach (Type type in types)
{
    if (type.ContainsGenericParameters) continue;
    MethodBase[] methods;
    try { methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)).ToArray(); }
    catch (Exception exception)
    {
        failures.Add($"{type.FullName}: {Describe(exception)}");
        continue;
    }

    foreach (MethodBase method in methods)
    {
        if (method.IsAbstract || method.ContainsGenericParameters) continue;
        try
        {
            foreach (CustomAttributeData patch in method.GetCustomAttributesData()
                .Where(attribute => attribute.AttributeType.FullName == "HarmonyLib.HarmonyPatch"))
            {
                Type? target = patch.ConstructorArguments.Select(argument => argument.Value).OfType<Type>().FirstOrDefault();
                string? name = patch.ConstructorArguments.Select(argument => argument.Value).OfType<string>().FirstOrDefault();
                if (target is null || name is null) continue;
                foreach (MethodInfo original in target.GetMethods(BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.Public | BindingFlags.NonPublic).Where(candidate => candidate.Name == name))
                {
                    foreach (ParameterInfo parameter in original.GetParameters())
                    {
                        if (!parameter.ParameterType.IsByRef) continue;
                        Type? element = parameter.ParameterType.GetElementType();
                        if (element is null || element.IsValueType) continue;
                        for (Type? current = element; current is not null; current = current.BaseType)
                            if (current.FullName == "Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase")
                            {
                                failures.Add($"{type.FullName}.{method.Name}: unsafe native patch target " +
                                    $"{target.FullName}.{name}, by-reference IL2CPP object argument {parameter.Name}.");
                                break;
                            }
                    }
                }
            }
            if (method.GetMethodBody() is null) continue;
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
            prepared++;
        }
        catch (Exception exception)
        {
            failures.Add($"{type.FullName}.{method.Name}: {Describe(exception)}");
        }
    }
}

Console.WriteLine($"JIT-prepared {prepared} methods in {types.Length} types against {bepinex}.");
foreach (string failure in failures) Console.WriteLine("FAIL " + failure);
return failures.Count == 0 ? 0 : 1;

static string Describe(Exception exception)
{
    while (exception is TargetInvocationException or TypeInitializationException && exception.InnerException is not null)
        exception = exception.InnerException;
    return $"{exception.GetType().Name}: {exception.Message}";
}

sealed class InteropContext : AssemblyLoadContext
{
    private readonly string[] _probe;

    public InteropContext(string[] probe) : base("interop-check") => _probe = probe;

    protected override Assembly? Load(AssemblyName name)
    {
        foreach (string directory in _probe)
        {
            string candidate = Path.Combine(directory, name.Name + ".dll");
            if (File.Exists(candidate)) return LoadFromAssemblyPath(candidate);
        }
        return null;
    }
}