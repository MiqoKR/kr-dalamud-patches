using System.Text.Json;
using KrDalamudPatchManager.Modules;

namespace KrDalamudPatchManager;

internal sealed partial class PatchModule
{
    // Reuse both historical markers: never make a new "original" out of patched files.
    private static readonly PatchModule Login = new(
        "hasel-login", "HaselTweaks 로그인 감정표현", "호환성", "HaselTweaks",
        ["50.0.6.0"], ["HaselTweaks.dll"], "KR PlayActionTimeline",
        (plugin, _) => TryVerify(() => LobbyTimelineCompatibility.VerifyHasel(plugin)),
        patchToStaging: LobbyTimelineCompatibility.PatchHasel,
        originalHashesByVersion: new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["50.0.6.0"] = new Dictionary<string, string>
            {
                ["HaselTweaks.dll"] = "ECD223147FD2CE967A2CEBDB2B929EE99CF7986D7E6F4EC42012CAB336EBA185",
            },
        },
        validateUnsupportedVersion: (dir, hook) => LobbyTimelineCompatibility.NeedsLoginFix(dir, hook));

    private ModuleStatus HaselStatus(string root)
    {
        var ui = SingleStatus(root);
        if (ui.IsError) return ui;
        try
        {
            var context = Discover(root);
            var login = Login.FindMarker(context) != null;
            if (!ui.IsPatched && FindMarker(context) != null)
                throw new InvalidOperationException("기존 UI 패치 불일치 · 원본 복원 후 재적용");
            if (login && !Login.verify(context.PluginDirectory, context.HookDirectory))
                throw new InvalidOperationException("로그인 패치 기록과 DLL 불일치");
            var needsLogin = LobbyTimelineCompatibility.NeedsLoginFix(context.PluginDirectory, context.HookDirectory);
            if (needsLogin) Login.RequireKnownOriginalHash(context);
            if (ui.IsPatched && (needsLogin || login))
                LobbyTimelineCompatibility.RequireVoidApi(context.PluginDirectory);
            if (!ui.IsPatched || needsLogin)
                return new(ui.Version, ui.IsPatched ? "로그인 감정표현 보완 가능" :
                    needsLogin ? "UI · 로그인 통합 적용 가능" : ui.Message, false, false, true, ui.CanRestore || login);
            return login ? new(ui.Version, "적용됨 · UI + 로그인 감정표현", true, false, false, true) : ui;
        }
        catch (Exception e) { return new(ui.Version, e.Message, false, true, false, ui.CanRestore); }
    }

    private void CheckBundleMarker(ModuleContext context)
    {
        var path = FindMarker(context);
        if (path == null) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var marker = doc.RootElement;
        var backup = Path.GetFullPath(marker.GetProperty("backupDirectory").GetString()!);
        var root = Path.Combine(context.ProfileRoot, "kr-patch-backups", PluginFolder, context.Version);
        if (!backup.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            marker.GetProperty("module").GetString() != Id ||
            marker.GetProperty("pluginVersion").GetString() != context.Version ||
            Files.Any(file => !File.Exists(Path.Combine(backup, file)) ||
                marker.GetProperty("files").GetProperty(file).GetString() != HashFile(Path.Combine(context.PluginDirectory, file))))
            throw new InvalidOperationException($"{Name}: 원본 백업 또는 설치 기록이 일치하지 않습니다.");
        RequireKnownOriginalHashes(backup, context.Version);
    }

    private string ChangeHasel(string root, bool restore)
    {
        var context = Discover(root);
        var dir = context.PluginDirectory;
        if (Login.Discover(root).PluginDirectory != dir)
            throw new InvalidOperationException("HaselTweaks 설치 버전이 일치하지 않습니다.");
        CheckBundleMarker(context);
        Login.CheckBundleMarker(context);
        var uiMarker = FindMarker(context);
        var loginMarker = Login.FindMarker(context);
        var status = restore ? null : HaselStatus(root);
        if (status?.IsError == true) throw new InvalidOperationException(status.Message);
        if (status?.IsPatched == true) return $"{Name}: 이미 적용되어 있습니다.";
        if (restore && uiMarker == null && loginMarker == null)
            throw new InvalidOperationException("HaselTweaks 원본 백업이 없습니다.");

        var snapshot = Directory.CreateTempSubdirectory("kr-hasel-").FullName;
        string[] markers = [ManagerMarker, Login.ManagerMarker];
        var originals = Files.Concat(Login.Files).Concat(markers.Where(m => File.Exists(Path.Combine(dir, m)))).ToArray();
        try
        {
            CopyFiles(dir, snapshot, originals);
            EnsureGameStopped();
            try
            {
                if (restore)
                {
                    if (loginMarker != null) Login.RestoreSingle(root);
                    if (uiMarker != null) RestoreSingle(root);
                    return $"{Name}: 원본 복원 완료";
                }

                if (!verify(dir, context.HookDirectory))
                {
                    if (uiMarker != null)
                        throw new InvalidOperationException("기존 UI 패치가 현재 Hook과 다릅니다. 원본 복원 후 재적용하세요.");
                    ApplySingle(root);
                }
                if (LobbyTimelineCompatibility.NeedsLoginFix(dir, context.HookDirectory))
                {
                    LobbyTimelineCompatibility.RequireVoidApi(dir);
                    Login.ApplySingle(root);
                }
                if (!HaselStatus(root).IsPatched) throw new InvalidOperationException("HaselTweaks 통합 검증 실패");
                return $"{Name}: 적용 완료 · 기존 원본 백업 유지";
            }
            catch
            {
                CopyFiles(snapshot, dir, originals);
                foreach (var marker in markers.Except(originals))
                    File.Delete(Path.Combine(dir, marker));
                throw;
            }
        }
        finally { TryDeleteDirectory(snapshot); }
    }
}
