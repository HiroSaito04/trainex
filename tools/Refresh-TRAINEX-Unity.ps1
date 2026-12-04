# Refresh Unity from the latest unmodified TRAiNEX_Cabin_Final_Design.blend.
# Run from PowerShell: powershell -ExecutionPolicy Bypass -File .\tools\Refresh-TRAINEX-Unity.ps1
param([string]$BlenderExecutable = '')
$ErrorActionPreference = 'Stop'
$trainex = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$unity = Join-Path $trainex 'unity\TRAINEX-Unity-Web'
if (!(Test-Path $unity)) { throw "Missing Unity project: $unity" }
$source = Join-Path $trainex 'models\blender\cabin\TRAiNEX_Cabin_Final_Design.blend'
if (!(Test-Path $source)) { $source = Join-Path $unity 'SourceBlender\TRAiNEX_Cabin_Final_Design.blend' }
if (!(Test-Path $source)) { throw 'Original Blender model not found in models/blender/cabin or Unity SourceBlender.' }
$py = Join-Path $unity 'Tools\export_current_blend.py'
$out = Join-Path $unity 'Assets\TRAINEX\Models\TRAINEX_Cabin.glb'
$pose = Join-Path $unity 'Assets\TRAINEX\Settings\DriverCameraPose.json'
if (!$BlenderExecutable) { $BlenderExecutable = $env:TRAINEX_BLENDER_BIN }
if (!$BlenderExecutable) {
  $candidates = @('C:\Program Files\Blender Foundation\Blender 5.1\blender.exe',
                  'C:\Program Files\Blender Foundation\Blender 5.2\blender.exe',
                  'C:\Program Files\Blender Foundation\Blender 5.0\blender.exe')
  $BlenderExecutable = $candidates | Where-Object {Test-Path $_} | Select-Object -First 1
}
if (!$BlenderExecutable -or !(Test-Path $BlenderExecutable)) {
  throw 'Cannot find Blender. Supply -BlenderExecutable "C:\...\blender.exe" or set TRAINEX_BLENDER_BIN.'
}
Write-Host 'TRAINEX Unity safe refresh' -ForegroundColor Cyan
Write-Host "Source: $source"
Write-Host "Blender: $BlenderExecutable"
Write-Host "Unity GLB: $out"
Write-Host 'Cutters stay in Blender. Unity will hide their renderers, not delete them.'
& $BlenderExecutable --background "$source" --python "$py" -- "$out" "$pose"
if ($LASTEXITCODE -ne 0) { throw "Blender export failed with exit code $LASTEXITCODE; source file unchanged." }
if (!(Test-Path $out) -or (Get-Item $out).Length -lt 4096) { throw 'Output GLB is missing or suspiciously small.' }
if (!(Test-Path $pose)) { throw 'User_Default_POV camera metadata missing.' }
Write-Host 'Success. In Unity, allow re-import, then choose TRAINEX > Advanced > Recreate Cabin Scene.' -ForegroundColor Green
