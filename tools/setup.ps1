<#
  One-time setup of a Skywatch development environment.
  Run from the repository root:   powershell -ExecutionPolicy Bypass -File tools\setup.ps1

  What it does (safe to re-run):
    1. Checks the required tools.
    2. Links <KSP-Dev>\GameData\Skywatch -> <repo>\GameData\Skywatch (directory junction).
    3. Initialises git if needed.
#>
param(
    [string]$KspRoot = $(if ($env:KSP_ROOT) { $env:KSP_ROOT } else { 'D:\KSP\KSP-Dev' })
)

$ErrorActionPreference = 'Stop'
$Repo = Split-Path -Parent $PSScriptRoot

function Ok($m)   { Write-Host "  [ok]   $m" -ForegroundColor Green }
function Warn($m) { Write-Host "  [warn] $m" -ForegroundColor Yellow }
function Fail($m) { Write-Host "  [fail] $m" -ForegroundColor Red; exit 1 }

Write-Host "Skywatch setup" -ForegroundColor Cyan
Write-Host "  repo:      $Repo"
Write-Host "  KSP dev:   $KspRoot"
Write-Host ""

# 1. Tools ---------------------------------------------------------------
Write-Host "1. Tools"
foreach ($tool in 'git', 'dotnet') {
    if (Get-Command $tool -ErrorAction SilentlyContinue) { Ok $tool } else { Warn "$tool not found on PATH" }
}
if (Get-Command csharp-ls -ErrorAction SilentlyContinue) { Ok 'csharp-ls' } else { Warn 'csharp-ls not found (optional, C# code intelligence: needs .NET 10 SDK, then dotnet tool install --global csharp-ls)' }
if (Get-Command rg -ErrorAction SilentlyContinue) { Ok 'rg (ripgrep)' } else { Warn 'rg not found (optional: winget install BurntSushi.ripgrep.MSVC)' }
$bash = 'C:\Program Files\Git\bin\bash.exe'
if (Test-Path $bash) { Ok 'Git Bash' } else { Warn "Git Bash not found at $bash (tools/lastlog.sh needs it)" }
if ($env:KSP_ROOT -ne $KspRoot) { Warn "KSP_ROOT is '$($env:KSP_ROOT)'. Run: setx KSP_ROOT `"$KspRoot`" and reopen terminals." } else { Ok "KSP_ROOT = $KspRoot" }

# 2. GameData junction ---------------------------------------------------
Write-Host "2. GameData link"
if (-not (Test-Path (Join-Path $KspRoot 'KSP_x64.exe'))) { Fail "KSP_x64.exe not found in $KspRoot" }

$source = Join-Path $Repo 'GameData\Skywatch'
$target = Join-Path $KspRoot 'GameData\Skywatch'
New-Item -ItemType Directory -Force -Path $source | Out-Null

if (Test-Path $target) {
    $item = Get-Item $target -Force
    if ($item.LinkType -eq 'Junction' -or $item.LinkType -eq 'SymbolicLink') {
        $current = @($item.Target)[0]
        if ($current -and ((Resolve-Path $current).Path -eq (Resolve-Path $source).Path)) {
            Ok "$target already links to the repo"
        } else {
            Fail "$target links somewhere else ($current). Remove it and re-run."
        }
    } else {
        Fail "$target is a real folder. Move it away (old install?) and re-run."
    }
} else {
    New-Item -ItemType Junction -Path $target -Target $source | Out-Null
    Ok "created junction $target -> $source"
}

# 3. Git -----------------------------------------------------------------
Write-Host "3. Git"
Push-Location $Repo
try {
    if (-not (Test-Path (Join-Path $Repo '.git'))) {
        git init -b main | Out-Null
        Ok 'git repository initialised (branch main)'
    } else {
        Ok 'git repository already exists'
    }
} finally { Pop-Location }

Write-Host ""
Write-Host "Done. Next: dotnet build Skywatch.sln  ->  open KSP-Dev  ->  look for '[Skywatch] Skywatch 0.0.1.0 loaded' in KSP.log" -ForegroundColor Cyan
