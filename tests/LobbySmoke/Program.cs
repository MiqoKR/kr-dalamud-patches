using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length != 3) throw new ArgumentException("Expected patched TitleEdit, HaselTweaks and KR hook directories.");
const BindingFlags flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
Assembly Load(string plugin, string dir)
{
    var context = new AssemblyLoadContext(plugin);
    context.Resolving += (loader, name) =>
    {
        foreach (var folder in new[] { dir, args[2] })
        {
            var file = Path.GetFullPath(Path.Combine(folder, name.Name + ".dll"));
            if (File.Exists(file)) return loader.LoadFromAssemblyPath(file);
        }
        return null;
    };
    return context.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(dir, plugin + ".dll")));
}
MethodInfo Prepare(Assembly assembly, string type, string name)
{
    var method = assembly.GetType(type, true).GetMethods(flags).Single(m => m.Name == name);
    RuntimeHelpers.PrepareMethod(method.MethodHandle);
    Console.WriteLine($"JIT OK: {method}");
    return method;
}
var title = Load("TitleEdit", args[0]);
var pose = Prepare(title, "TitleEdit.PluginServices.EmoteService", "GetEmotesByPoseType");
// Call only the rewritten pure lookup body; never run native game calls in this test.
var reader = new DynamicMethod("ReadPose", typeof(Span<ushort>), [typeof(byte)], true);
var il = reader.GetILGenerator();
il.Emit(OpCodes.Ldnull);
il.Emit(OpCodes.Ldarg_0);
il.Emit(OpCodes.Call, pose);
il.Emit(OpCodes.Ret);
var lookup = reader.CreateDelegate<ReadPose>();
ushort[][] expected = [[91,92,107,108,218,219],[93],[95,96,254,255],[97,98,117],[99,100],[243,244,253],[91,92,107,108,218,219]];
for (int i = 0; i <= byte.MaxValue; i++)
    if (!lookup((byte)i).SequenceEqual(i < expected.Length ? expected[i] : Array.Empty<ushort>()))
        throw new InvalidOperationException($"Wrong pose group {i}");
Console.WriteLine("PASS: all 256 pose inputs");
const string lobby = "TitleEdit.PluginServices.Lobby.LobbyService";
var detour = Prepare(title, lobby, "PlayActionTimelineHookDetour");
var callback = detour.GetParameters()[0].ParameterType.GetElementType()
    .GetNestedType("Delegates", flags).GetNestedType("PlayActionTimeline", flags);
if (detour.ReturnType != callback.GetMethod("Invoke").ReturnType) throw new InvalidOperationException("Delegate mismatch");
Prepare(title, lobby, "HookAnimation");
Prepare(title, "TitleEdit.Utility.GuiUtils", "DrawAnimationControls");
Prepare(Load("HaselTweaks", args[1]), "HaselTweaks.Tweaks.EnhancedLoginLogout", "PlayEmote");
delegate Span<ushort> ReadPose(byte value);
