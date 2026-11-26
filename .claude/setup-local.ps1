<#
  Claude Code local settings for this repo (machine-specific, not committed).
  Run from the repository root:   powershell -ExecutionPolicy Bypass -File .claude\setup-local.ps1

  Writes .claude\settings.local.json so Claude Code can read the KSP reference folder
  (decompiled game code + reference mod sources). Does nothing if the file already exists.
#>
param(
    [string]$ReferenceDir = 'D:\KSP\ksp-reference'
)

$ErrorActionPreference = 'Stop'
$Repo = Split-Path -Parent $PSScriptRoot

function Ok($m)   { Write-Host "  [ok]   $m" -ForegroundColor Green }
function Warn($m) { Write-Host "  [warn] $m" -ForegroundColor Yellow }

Write-Host "Claude Code local settings" -ForegroundColor Cyan
if (Get-Command claude -ErrorAction SilentlyContinue) { Ok 'claude' } else { Warn 'claude not found on PATH' }
if (-not (Test-Path $ReferenceDir)) { Warn "$ReferenceDir not found (phase 7 of the setup guide)" }

$localSettings = Join-Path $Repo '.claude\settings.local.json'
$refForward = $ReferenceDir -replace '\\', '/'
if (Test-Path $localSettings) {
    Warn ".claude\settings.local.json already exists; not overwriting. Make sure it lists $refForward in permissions.additionalDirectories."
} else {
    $json = @"
{
  "permissions": {
    "additionalDirectories": ["$refForward"]
  }
}
"@
    # WriteAllText = UTF-8 without BOM (a BOM breaks JSON parsing in Claude Code).
    [System.IO.File]::WriteAllText($localSettings, $json)
    Ok "wrote .claude\settings.local.json (reference folder readable by Claude Code)"
}
