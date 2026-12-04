# Standalone Unity project variant: open PowerShell in Unity project folder.
param([string]$BlenderExecutable = '')
$ErrorActionPreference = 'Stop'
$unity = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$source = Join-Path $unity 'SourceBlender\TRAiNEX_Cabin_Final_Design.blend'
if (!(Test-Path $source)) {throw "Source Blender file not found: $source"}
$py = Join-Path $unity 'Tools\export_current_blend.py'
$out = Join-Path $unity 'Assets\TRAINEX\Models\TRAINEX_Cabin.glb'
$pose = Join-Path $unity 'Assets\TRAINEX\Settings\DriverCameraPose.json'
if (!$BlenderExecutable) {$BlenderExecutable = $env:TRAINEX_BLENDER_BIN}
if (!$BlenderExecutable) {$BlenderExecutable = 'C:\Program Files\Blender Foundation\Blender 5.1\blender.exe'}
if (!(Test-Path $BlenderExecutable)) {throw "Blender executable not found: $BlenderExecutable"}
& $BlenderExecutable --background "$source" --python "$py" -- "$out" "$pose"
if ($LASTEXITCODE -ne 0) {throw "Export failed: $LASTEXITCODE"}
Write-Host 'Export complete. Refresh Unity imports, then choose TRAINEX > 1 - Create or Refresh Unity Driver Cabin.'
