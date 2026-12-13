using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Security.Cryptography;

namespace KrDalamudPatchManager.Modules;

internal static class TitleEditPatchCore
{
    internal const string Version = "3.1.1.1";
    internal const string FileName = "TitleEdit.dll";
    internal const string OriginalHash = "9C5953474055E4392B1AEB784ED3A89FA83E3992A97DAA7AC5C414D600687131";
    private const string Lobby = "TitleEdit.PluginServices.Lobby.LobbyService";
    private const string Character = "FFXIVClientStructs.FFXIV.Client.Game.Character.Character*";
    private const string OriginalSignature = "E8 ?? ?? ?? ?? 48 8B 43 ?? 48 8B 0D";
    private const string KrSignature = "E8 ?? ?? ?? ?? 48 8B 43 08 48 8B 0D ?? ?? ?? ?? 0F B7 90 8C 00 00 00 48 83 C4 30 5B E9";
    // This KR build has two matches for the original signature. Only the
    // second one accesses TimelineContainer.OwnerObject and Flags3.
    private const string TestedGameHash = "68EAEE9BB50EBCDCF680287B12804EF32EF99BB33567A18074B40F6F4F0A518E";

    private static CustomAttribute TimelineSignature(AssemblyDefinition assembly) =>
        assembly.MainModule.GetType(Lobby).Fields.Single(f => f.Name == "setupTimeline" && f.FieldType.IsFunctionPointer)
            .CustomAttributes.Single(a => a.AttributeType.FullName == "Dalamud.Utility.Signatures.SignatureAttribute"
                && a.ConstructorArguments.Count == 1);

    internal static bool IsAnimated(string directory)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, FileName));
        var targets = Targets(assembly);
        return TimelineSignature(assembly).ConstructorArguments[0].Value as string == KrSignature &&
            targets.All(m => m.Body.Instructions.Count > 1) &&
            targets[0].Body.Instructions.Any(i => i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference { Name: "SetupCharacterAnimations", DeclaringType.FullName: Lobby });
    }

    internal static bool HasPoseFix(string directory)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, FileName));
        return LobbyTimelineCompatibility.TitleVerified(assembly.MainModule);
    }

    private static MethodDefinition[] Targets(AssemblyDefinition assembly)
    {
        if (assembly.Name.Name != "TitleEdit" || assembly.Name.Version < System.Version.Parse(Version))
            throw new InvalidOperationException("TitleEdit DLL 버전이 검증된 버전과 다릅니다.");

        var lobby = assembly.MainModule.GetType(Lobby)
            ?? throw new InvalidOperationException("TitleEdit 로비 서비스를 찾지 못했습니다.");
        MethodDefinition Require(string name, params string[] parameters) =>
            lobby.Methods.Single(m => m.Name == name && m.IsPrivate && !m.IsStatic && m.HasBody &&
                m.ReturnType.MetadataType == MetadataType.Void &&
                m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameters));

        // Animate also resets the character and hides it until AnimationTick.
        // Bypass the whole custom state transition rather than half of it.
        return [
            Require("Animate", Character, "System.UInt64", "TitleEdit.Data.Persistence.LocationModel"),
            Require("ResetCharacterAnimationState", Character),
            Require("AnimationTick"),
        ];
    }

    internal static bool GameVerified()
    {
        try
        {
            using var game = File.OpenRead(CommonUiAddressPatchCore.FindGameExecutable());
            return Convert.ToHexString(SHA256.HashData(game)) == TestedGameHash;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    // Only accept later versions with unchanged animation and pose IL, not
    // arbitrary DLLs with the same method names. Backups use timestamp directories.
    internal static void ValidateOriginal(string source, string hook)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(source, FileName));
        _ = Targets(assembly);
        var methods = assembly.MainModule.GetType(Lobby).Methods.Where(m => m.Name is
            "SetupCharacterAnimations" or "HookAnimation" or "PlayActionTimelineHookDetour" or
            "Animate" or "ResetCharacterAnimationState" or "AnimationTick")
            .Append(assembly.MainModule.GetType("TitleEdit.PluginServices.EmoteService")
                .Methods.Single(m => m.Name == "GetEmotesByPoseType"));
        var body = string.Join('\n', methods.SelectMany(m =>
            m.Body.Instructions.Select(i => i.ToString()).Prepend(m.FullName)));
        if (assembly.Name.Version <= System.Version.Parse(Version) ||
            TimelineSignature(assembly).ConstructorArguments[0].Value as string != OriginalSignature ||
            Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body))) !=
                "B11F13608BFCD9076E1B5CD498F8462A8240311AF5FF289EEF29BBC30CE97EE3")
            throw new InvalidOperationException("TitleEdit 로비 또는 포즈 구조가 검증된 원본과 다릅니다.");
        LobbyTimelineCompatibility.PatchTitle(assembly.MainModule, hook);
    }

    public static void Patch(string source, string hook, string output) => Build(source, hook, output, GameVerified());

    internal static void Build(string source, string hook, string output, bool animated)
    {
        if (animated && !GameVerified())
            throw new InvalidOperationException("검증된 한섭 게임 파일이 아닙니다. 로비 안정화 모드를 유지하세요.");
        using var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(hook);
        resolver.AddSearchDirectory(source);
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(source, FileName),
            new ReaderParameters { AssemblyResolver = resolver });
        var targets = Targets(assembly);
        if (!targets[0].Body.Instructions.Any(i => i.OpCode == OpCodes.Call &&
            i.Operand is MethodReference { Name: "SetupCharacterAnimations", DeclaringType.FullName: Lobby }))
            throw new InvalidOperationException("TitleEdit 로비 애니메이션 호출 구조가 다릅니다.");

        if (animated)
        {
            var signature = TimelineSignature(assembly);
            var arg = signature.ConstructorArguments[0];
            if (arg.Value as string != OriginalSignature)
                throw new InvalidOperationException("TitleEdit 초기화 시그니처가 원본과 다릅니다.");
            signature.ConstructorArguments[0] = new CustomAttributeArgument(arg.Type, KrSignature);
        }
        else
        {
            foreach (var method in targets)
            {
                method.Body = new MethodBody(method);
                method.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            }
        }

        LobbyTimelineCompatibility.PatchTitle(assembly.MainModule, hook);
        Directory.CreateDirectory(output);
        assembly.Write(Path.Combine(output, FileName));
        if (!HasPoseFix(output))
            throw new InvalidOperationException("TitleEdit 포즈 및 타임라인 검증 실패");
        if (animated)
        {
            if (!IsAnimated(output))
                throw new InvalidOperationException("TitleEdit 로비 애니메이션 패치 검증 실패");
        }
        else
            Verify(output, hook);
    }

    public static void Verify(string directory, string hook)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, FileName));
        foreach (var method in Targets(assembly))
        {
            if (method.Body.Instructions.Count != 1 || method.Body.Instructions[0].OpCode != OpCodes.Ret ||
                method.Body.HasExceptionHandlers || method.Body.HasVariables)
                throw new InvalidOperationException($"TitleEdit 로비 애니메이션 우회 미적용: {method.Name}");
        }

        if (assembly.MainModule.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
            .SelectMany(m => m.Body.Instructions).Any(i =>
                i.Operand is MethodReference { Name: "SetupCharacterAnimations", DeclaringType.FullName: Lobby }))
            throw new InvalidOperationException("TitleEdit 로비 애니메이션 초기화 호출이 남아 있습니다.");
    }
}
