using Mono.Cecil;
using Mono.Cecil.Cil;

namespace KrDalamudPatchManager.Modules;

internal static class LobbyTimelineCompatibility
{
    private const string Timeline = "FFXIVClientStructs.FFXIV.Client.Game.Character.TimelineContainer";
    private const string Delegate = Timeline + "/Delegates/PlayActionTimeline";
    private const string Lobby = "TitleEdit.PluginServices.Lobby.LobbyService";
    private const string HaselFile = "HaselTweaks.dll";
    private const string Player = "HaselTweaks.Tweaks.EnhancedLoginLogout";

    // KR ClientStructs 7.57 declares both the member and delegate as void.
    // Only change the managed call sites; never replace shared runtime assemblies.
    internal static void RequireVoidApi(string directory)
    {
        using var api = AssemblyDefinition.ReadAssembly(Path.Combine(directory, "FFXIVClientStructs.dll"));
        var member = api.MainModule.GetType(Timeline).Methods.Single(m => m.Name == "PlayActionTimeline");
        var invoke = api.MainModule.GetType(Delegate).Methods.Single(m => m.Name == "Invoke");
        if (member.ReturnType.MetadataType != MetadataType.Void || invoke.ReturnType.MetadataType != MetadataType.Void ||
            !member.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(new[] { "System.UInt16", "System.UInt16", "System.Void*" }) ||
            !invoke.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(
                new[] { Timeline + "*", "System.UInt16", "System.UInt16", "System.Void*" }))
            throw new InvalidOperationException("KR PlayActionTimeline 호출 형식이 다릅니다.");
    }

    private static Instruction Call(MethodDefinition method, string type, string name) =>
        method.Body.Instructions.Single(i => i.OpCode.Code is Code.Call or Code.Callvirt &&
            i.Operand is MethodReference r && r.Name == name && r.DeclaringType.FullName == type);

    public static void PatchHasel(string source, string hook, string output)
    {
        // Keep full metadata scans separate from the writer: Cecil lazily loads
        // references, and enumeration order changes the serialized metadata.
        if (!NeedsLoginFix(source, hook))
            throw new InvalidOperationException("로그인 감정표현 패치 대상이 아닙니다.");
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(source);
        resolver.AddSearchDirectory(hook);
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(source, HaselFile),
            new ReaderParameters { AssemblyResolver = resolver });
        var play = assembly.MainModule.GetType(Player).Methods.Single(m => m.Name == "PlayEmote");
        var call = Call(play, Timeline, "PlayActionTimeline");
        var reference = (MethodReference)call.Operand;
        if (reference.ReturnType.MetadataType != MetadataType.Boolean || call.Next.OpCode != OpCodes.Pop)
            throw new InvalidOperationException("로그인 감정표현 호출 구조가 다릅니다.");
        reference.ReturnType = assembly.MainModule.TypeSystem.Void;
        call.Next.OpCode = OpCodes.Nop;
        Directory.CreateDirectory(output);
        assembly.Write(Path.Combine(output, HaselFile));
        VerifyHasel(output);
    }

    internal static bool NeedsLoginFix(string directory, string hook)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, HaselFile));
        if (!NeedsLoginFix(assembly.MainModule)) return false;
        RequireVoidApi(hook);
        return true;
    }

    private static bool NeedsLoginFix(ModuleDefinition module)
    {
        if (module.Assembly.Name.Name != "HaselTweaks")
            throw new InvalidOperationException("HaselTweaks DLL이 아닙니다.");
        var references = module.GetMemberReferences().OfType<MethodReference>().Where(r =>
            r.Name == "PlayActionTimeline" && r.DeclaringType.FullName == Timeline &&
            r.ReturnType.MetadataType == MetadataType.Boolean).ToArray();
        if (references.Length == 0) return false;
        var play = module.GetType(Player)?.Methods.SingleOrDefault(m => m.Name == "PlayEmote" && m.HasBody);
        if (play != null && references.Length == 1 && references[0].HasThis &&
            references[0].Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(
                new[] { "System.UInt16", "System.UInt16", "System.Void*" }))
        {
            var call = Call(play, Timeline, "PlayActionTimeline");
            if (call.Operand == references[0] && call.Next?.OpCode == OpCodes.Pop &&
                module.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
                    .SelectMany(m => m.Body.Instructions).Count(i => i.Operand == references[0]) == 1)
                return true;
        }
        throw new InvalidOperationException("HaselTweaks 로그인 감정표현 호출 구조가 다릅니다.");
    }

    public static void VerifyHasel(string directory)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, HaselFile));
        var play = assembly.MainModule.GetType(Player).Methods.Single(m => m.Name == "PlayEmote");
        var call = Call(play, Timeline, "PlayActionTimeline");
        if (((MethodReference)call.Operand).ReturnType.MetadataType != MetadataType.Void || call.Next.OpCode != OpCodes.Nop)
            throw new InvalidOperationException("HaselTweaks 로그인 감정표현 호환 미적용");
    }

    internal static void PatchTitle(ModuleDefinition module, string hook)
    {
        RequireVoidApi(hook);
        var detour = module.GetType(Lobby).Methods.Single(m => m.Name == "PlayActionTimelineHookDetour");
        var invoke = Call(detour, Delegate, "Invoke");
        var reference = (MethodReference)invoke.Operand;
        if (invoke.Next.OpCode != OpCodes.Ret || reference.ReturnType.MetadataType != MetadataType.Boolean ||
            detour.ReturnType.MetadataType != MetadataType.Boolean)
            throw new InvalidOperationException("TitleEdit 타임라인 반환 형식이 다릅니다.");
        detour.ReturnType = reference.ReturnType = module.TypeSystem.Void;

        // The KR build has the seven pose groups but not the public 7.58
        // PoseTypeInfoList wrapper. Use the KR order (pose 0 is handled by the caller).
        ushort[][] poses = [
            [91, 92, 107, 108, 218, 219], [93], [95, 96, 254, 255],
            [97, 98, 117], [99, 100], [243, 244, 253], [91, 92, 107, 108, 218, 219]
        ];
        var get = PoseMethod(module);
        if (!get.Body.Instructions.Any(i => i.Operand is MethodReference { Name: "get_EmotesSpan" }) ||
            get.ReturnType is not GenericInstanceType span || span.FullName != "System.Span`1<System.UInt16>")
            throw new InvalidOperationException("TitleEdit 포즈 조회 구조가 다릅니다.");
        var ctor = new MethodReference(".ctor", module.TypeSystem.Void, span) { HasThis = true };
        ctor.Parameters.Add(new ParameterDefinition(new ArrayType(span.ElementType.GenericParameters.Single())));
        get.Body = new MethodBody(get);
        var il = get.Body.GetILProcessor();
        var cases = poses.Select(p => il.Create(OpCodes.Ldc_I4, p.Length)).ToArray();
        var wrap = il.Create(OpCodes.Newobj, ctor);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Switch, cases);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Newarr, module.TypeSystem.UInt16);
        il.Emit(OpCodes.Br, wrap);
        for (int group = 0; group < poses.Length; group++)
        {
            il.Append(cases[group]);
            il.Emit(OpCodes.Newarr, module.TypeSystem.UInt16);
            for (int j = 0; j < poses[group].Length; j++)
            {
                il.Emit(OpCodes.Dup);
                il.Emit(OpCodes.Ldc_I4, j);
                il.Emit(OpCodes.Ldc_I4, (int)poses[group][j]);
                il.Emit(OpCodes.Stelem_I2);
            }
            il.Emit(OpCodes.Br, wrap);
        }
        il.Append(wrap);
        il.Emit(OpCodes.Ret);
    }

    private static MethodDefinition PoseMethod(ModuleDefinition module) =>
        module.GetType("TitleEdit.PluginServices.EmoteService").Methods.Single(m => m.Name == "GetEmotesByPoseType");

    internal static bool TitleVerified(ModuleDefinition module)
    {
        var detour = module.GetType(Lobby).Methods.Single(m => m.Name == "PlayActionTimelineHookDetour");
        return detour.ReturnType.MetadataType == MetadataType.Void &&
            ((MethodReference)Call(detour, Delegate, "Invoke").Operand).ReturnType.MetadataType == MetadataType.Void &&
            PoseMethod(module).Body.Instructions.Any(i => i.OpCode == OpCodes.Switch && i.Operand is Instruction[] { Length: 7 }) &&
            !module.GetTypeReferences().Any(t => t.Name is "PoseTypeInfo" or "PoseTypeInfoList");
    }
}
