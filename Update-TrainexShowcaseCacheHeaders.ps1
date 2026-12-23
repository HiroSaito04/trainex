# Optional: add HTTP caching for the immutable versioned showcase asset.
# Run from the extracted TRAINEX root; preserves other Vercel settings.
$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot 'apps/web/vercel.json'
if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing $path" }
$config = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
$source = '/models/trainex-showcase-lossless-v3.glb.gz'
$rules = @($config.headers | Where-Object { $_ -and $_.source -eq $source })
if ($rules.Count -gt 1) { throw "Multiple existing rules for $source. Review manually." }
if ($rules.Count -eq 0) {
    $rule = [pscustomobject]@{source=$source;headers=@()}
    $newRules = @($config.headers | Where-Object { $_ }) + @($rule)
    if ($null -eq $config.PSObject.Properties['headers']) { $config | Add-Member -NotePropertyName headers -NotePropertyValue $newRules }
    else { $config.headers = $newRules }
} else { $rule = $rules[0] }
$otherHeaders = @($rule.headers | Where-Object { $_ -and $_.key -notin @('Cache-Control','Content-Type') })
$newHeaders = $otherHeaders + @(
    [pscustomobject]@{key='Cache-Control';value='public, max-age=31536000, immutable'},
    [pscustomobject]@{key='Content-Type';value='application/octet-stream'}
)
if ($null -eq $rule.PSObject.Properties['headers']) { $rule | Add-Member -NotePropertyName headers -NotePropertyValue $newHeaders }
else { $rule.headers = $newHeaders }
$json = $config | ConvertTo-Json -Depth 100
[System.IO.File]::WriteAllText($path, $json + [Environment]::NewLine, [System.Text.UTF8Encoding]::new($false))
Write-Host 'Versioned showcase HTTP caching configured. Redeploy to activate.'
