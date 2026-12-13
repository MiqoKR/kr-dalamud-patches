param(
    [Parameter(Mandatory)][string]$PluginDirectory,
    [Parameter(Mandatory)][string]$HookDirectory
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $repo 'src\KrDalamudPatchManager\bin\Release\net10.0-windows\win-x64'
$manager = Join-Path $bin 'KR.Dalamud.PatchManager.dll'
Add-Type -Path (Join-Path $bin 'Mono.Cecil.dll')
$profile = Join-Path $repo ('test-output\titleedit-' + [guid]::NewGuid().ToString('N'))
$hook = Join-Path $profile 'addon\Hooks\test'
$plugin = Join-Path $profile 'installedPlugins\TitleEdit\3.1.1.1'
New-Item -ItemType Directory -Path $hook,$plugin | Out-Null
foreach ($name in 'Dalamud.dll','Lumina.Excel.dll','Lumina.dll','FFXIVClientStructs.dll','Dalamud.Bindings.ImGui.dll','InteropGenerator.Runtime.dll') {
    Copy-Item -LiteralPath (Join-Path $HookDirectory $name) -Destination $hook
}
$original = Join-Path $PluginDirectory 'TitleEdit.dll'
$dll = Join-Path $plugin 'TitleEdit.dll'
$marker = Join-Path $plugin 'KR.Dalamud.PatchManager.titleedit.json'
Copy-Item -LiteralPath $original -Destination $dll
$before = (Get-FileHash -LiteralPath $dll).Hash
function Invoke-Module([string]$action) {
    dotnet $manager $action $profile titleedit
    if ($LASTEXITCODE) { throw "TitleEdit smoke failed: $action" }
}
$gamePath = $env:KR_FFXIV_GAME_EXE
try {
    $env:KR_FFXIV_GAME_EXE = $original
    Invoke-Module '--apply-module'
} finally { $env:KR_FFXIV_GAME_EXE = $gamePath }
$after = (Get-FileHash -LiteralPath $dll).Hash
$backup = (Get-Content -LiteralPath $marker -Raw | ConvertFrom-Json).backupDirectory
if ($before -eq $after -or (Get-FileHash (Join-Path $backup 'TitleEdit.dll')).Hash -ne $before) {
    throw 'Original backup or patched hash mismatch'
}
function Get-Methods([string]$path) {
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path)
    try {
        $map = @{}
        foreach ($type in $assembly.MainModule.GetTypes()) {
            foreach ($method in $type.Methods) {
                if ($method.HasBody) {
                    $key = $method.FullName -replace '^System.Boolean (TitleEdit\.PluginServices\.Lobby\.LobbyService::PlayActionTimelineHookDetour\()', 'System.Void $1'
                    $map[$key] = $method.Body.Instructions -join "`n"
                }
            }
        }
        return $map
    } finally { $assembly.Dispose() }
}
$old = Get-Methods $original
$new = Get-Methods $dll
$changed = @($old.Keys | Where-Object { $old[$_] -cne $new[$_] })
$common = @($changed | Where-Object { $_ -match '(LobbyService::PlayActionTimelineHookDetour|EmoteService::GetEmotesByPoseType|LobbyService::HookAnimation)\(' })
if ($old.Count -ne $new.Count -or $changed.Count -ne 6 -or $common.Count -ne 3) { throw "Unexpected IL changes: $changed" }
$binding = $common | Where-Object { $_ -match '::HookAnimation\(' }
if (($old[$binding] -replace 'System.Boolean TitleEdit.PluginServices.Lobby.LobbyService::PlayActionTimelineHookDetour','System.Void TitleEdit.PluginServices.Lobby.LobbyService::PlayActionTimelineHookDetour') -cne $new[$binding]) {
    throw 'Unexpected change to animation binding'
}
foreach ($key in $changed) {
    if ($key -in $common) { continue }
    if ($key -notmatch 'LobbyService::(Animate\(FFXIV|ResetCharacterAnimationState\(|AnimationTick\()' -or
        $new[$key] -ne 'IL_0000: ret') { throw "Unexpected method: $key" }
}
Invoke-Module '--apply-module'
if ((Get-FileHash $dll).Hash -ne $after -or
    (Get-Content $marker -Raw | ConvertFrom-Json).backupDirectory -ne $backup) { throw 'Repeated apply changed backup' }
$gamePath = $env:KR_FFXIV_GAME_EXE
try {
    $env:KR_FFXIV_GAME_EXE = $original
    dotnet $manager --titleedit-mode $profile animated
    if ($LASTEXITCODE -ne 1 -or (Get-FileHash $dll).Hash -ne $after) { throw 'Wrong game accepted' }
} finally { $env:KR_FFXIV_GAME_EXE = $gamePath }
dotnet $manager --titleedit-mode $profile animated
if ($LASTEXITCODE) { throw 'Animation switch failed' }
$animated = Get-Methods $dll
if ($animated.Count -ne $old.Count -or @($old.Keys | Where-Object {
    if ($_ -in $common) { $new[$_] -cne $animated[$_] } else { $old[$_] -cne $animated[$_] }
}).Count) {
    throw 'Unexpected animation mode changes'
}
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll)
try {
    $field = $assembly.MainModule.GetType('TitleEdit.PluginServices.Lobby.LobbyService').Fields |
        Where-Object Name -eq 'setupTimeline'
    if ($field.CustomAttributes.ConstructorArguments.Value -ne 'E8 ?? ?? ?? ?? 48 8B 43 08 48 8B 0D ?? ?? ?? ?? 0F B7 90 8C 00 00 00 48 83 C4 30 5B E9') {
        throw 'Unexpected timeline signature'
    }
} finally { $assembly.Dispose() }
"Animated SHA256: $((Get-FileHash $dll).Hash)"
$animatedHash = (Get-FileHash $dll).Hash
Copy-Item -LiteralPath $dll -Destination (Join-Path $profile 'TitleEdit.dll')
"Profile: $profile"
dotnet $manager --titleedit-mode $profile safe
if ($LASTEXITCODE -or (Get-FileHash $dll).Hash -ne $after -or
    (Get-Content $marker -Raw | ConvertFrom-Json).backupDirectory -ne $backup) { throw 'Safe switch failed' }
Invoke-Module '--restore-module'
if ((Get-FileHash $dll).Hash -ne $before -or (Test-Path $marker)) { throw 'Restore mismatch' }
Invoke-Module '--apply-module'
if ((Get-FileHash $dll).Hash -ne $animatedHash) { throw 'Default mode was not animated on verified game' }
Invoke-Module '--restore-module'
"PASS: $($old.Count) methods checked; 6 safe / 3 animated modified; backup, repeated apply and restore verified. Patched hash: $after"
