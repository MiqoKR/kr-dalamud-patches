param(
    [Parameter(Mandatory)][string]$PluginDirectory,
    [Parameter(Mandatory)][string]$HookDirectory
)
# Use a verified 0.2.38.4 installation as the fixture. Do not write to that profile.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$manager = Join-Path $repo 'src\KrDalamudPatchManager\bin\Release\net10.0-windows\win-x64\KR.Dalamud.PatchManager.dll'
$root = Join-Path $repo ('test-output\hasel-bundle-' + [guid]::NewGuid().ToString('N'))
$hook = Join-Path $root 'addon\Hooks\test'
$plugin = Join-Path $root 'installedPlugins\HaselTweaks\50.0.6.0'
$files = @{'haseltweaks'=@('FFXIVClientStructs.dll','HaselCommon.dll'); 'hasel-login'=@('HaselTweaks.dll')}
New-Item -ItemType Directory -Path $hook,$plugin | Out-Null
Copy-Item "$HookDirectory\*.dll" -Destination $hook
Copy-Item "$PluginDirectory\*.dll" -Destination $plugin
function Run([string]$action) {
    dotnet $manager $action $root haseltweaks
    if ($LASTEXITCODE) { throw "Failed: $action" }
}
function Hash([string]$file) { (Get-FileHash -LiteralPath $file).Hash }
foreach ($mode in 'fresh','haseltweaks','hasel-login','both') {
    $before = @{}
    $markerHashes = @{}
    foreach ($id in $files.Keys) {
        $name = "KR.Dalamud.PatchManager.$id.json"
        $marker = Get-Content -LiteralPath "$PluginDirectory\$name" -Raw | ConvertFrom-Json
        $backup = Join-Path $root "kr-patch-backups\HaselTweaks\50.0.6.0\$mode-$id"
        $applied = $mode -in @('both',$id)
        New-Item -ItemType Directory -Path $backup | Out-Null
        foreach ($dll in $files[$id]) {
            $original = Join-Path $marker.backupDirectory $dll
            $before[$dll] = Hash $original
            Copy-Item -LiteralPath $original -Destination $backup
            $source = if ($applied) { "$PluginDirectory\$dll" } else { $original }
            Copy-Item -LiteralPath $source -Destination $plugin -Force
        }
        if ($applied) {
            $marker.backupDirectory = $backup
            $marker | ConvertTo-Json | Set-Content -LiteralPath "$plugin\$name"
            $markerHashes[$name] = Hash "$plugin\$name"
        }
    }
    Run '--apply-module'
    Run '--apply-module'
    foreach ($dll in $before.Keys) {
        if ((Hash "$plugin\$dll") -ne (Hash "$PluginDirectory\$dll")) { throw "$mode patch mismatch: $dll" }
    }
    foreach ($name in $markerHashes.Keys) {
        if ((Hash "$plugin\$name") -ne $markerHashes[$name]) { throw "Backup changed: $name" }
    }
    Run '--restore-module'
    foreach ($dll in $before.Keys) {
        if ((Hash "$plugin\$dll") -ne $before[$dll]) { throw "$mode restore mismatch: $dll" }
    }
    if (Get-ChildItem "$plugin\KR.Dalamud.PatchManager.*.json") { throw 'Marker left behind' }
    "PASS: $mode"
}
