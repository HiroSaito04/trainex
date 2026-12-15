param(
    [string]$Repo = "D:\trainex",
    [string]$Blender = "",
    [string]$Source = ""
)
$ErrorActionPreference = "Stop"
if (!$Source) { $Source = Join-Path $Repo "models\blender\cabin\TRAiNEX_Cabin_Final_Design.blend" }
if (!(Test-Path -LiteralPath $Source)) { throw "Missing source: $Source" }
if (!$Blender) {
    $command = Get-Command blender.exe -ErrorAction SilentlyContinue
    if ($command) { $Blender = $command.Source }
    else {
        $installRoot = Join-Path $env:ProgramFiles "Blender Foundation"
        $install = Get-ChildItem $installRoot -Filter blender.exe -File -Recurse -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1
        if ($install) { $Blender = $install.FullName }
    }
}
if (!$Blender -or !(Test-Path -LiteralPath $Blender)) {
    throw 'Blender not found. Rerun with -Blender "C:\path\to\blender.exe"'
}
$target = Join-Path $Repo "unity\TRAINEX-Unity-Web\Assets\TRAINEX\Models\TRAINEX_Cabin.glb"
if (!(Test-Path -LiteralPath $target)) { throw "Unity model not found: $target" }
if (Get-Process Unity -ErrorAction SilentlyContinue) { throw "Close Unity before exporting and installing." }
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$stage = Join-Path $env:USERPROFILE "Downloads\TRAiNEX-export-$stamp"
New-Item -ItemType Directory -Path $stage | Out-Null
$script = Join-Path $PSScriptRoot "bake_export.py"
$ErrorActionPreference = "Continue"
& $Blender --background $Source --python-exit-code 1 --python $script -- $stage 2>&1 | Tee-Object -FilePath (Join-Path $stage "blender-export.log")
$exit = $LASTEXITCODE
$ErrorActionPreference = "Stop"
$reportPath = Join-Path $stage "export-report.json"
if ($exit -ne 0 -or !(Test-Path $reportPath)) { throw "Export failed. Existing Unity GLB unchanged. Log: $stage" }
$report = Get-Content $reportPath -Raw | ConvertFrom-Json
$ready = Join-Path $stage "TRAINEX_Cabin.glb"
if ($report.status -ne "validated" -or !(Test-Path $ready)) { throw "Validation failed. Existing Unity GLB unchanged. Report: $reportPath" }
Write-Host "Validated export: $ready"
Write-Host "Existing Unity GLB will be backed up to $stage\Unity-old.glb."
$answer = Read-Host "Install the validated model and optional world EXR? Type YES"
if ($answer -cne "YES") { Write-Host "Not installed; staged output remains at $stage"; exit 0 }
Copy-Item -LiteralPath $target -Destination (Join-Path $stage "Unity-old.glb")
Copy-Item -LiteralPath $ready -Destination $target -Force
$sky = Join-Path $stage "TRAINEX_BlenderWorld.exr"
if (Test-Path $sky) {
    $skyTarget = Join-Path $Repo "unity\TRAINEX-Unity-Web\Assets\TRAINEX\Settings\TRAINEX_BlenderWorld.exr"
    if (Test-Path $skyTarget) { Copy-Item $skyTarget (Join-Path $stage "Unity-old-world.exr") }
    Copy-Item $sky $skyTarget -Force
}
Write-Host "Model installed. Original .blend and source .glb unchanged; Unity .meta retained."
Write-Host "Open Unity. Read the included README for scene refresh and material audit."
