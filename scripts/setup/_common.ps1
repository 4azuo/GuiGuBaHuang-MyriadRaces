<#
.SYNOPSIS
    Setup helpers of GuiGuBaHuang-MyriadRaces: the generic ones come from ModLib, this file adds its own.
.DESCRIPTION
    Dot-source from a setup script:  . (Join-Path $PSScriptRoot '_common.ps1')
    Generic helpers (output, prompts, repository, Steam / game, JSON): GuiGuBaHuang-ModLib\scripts\setup\_common.ps1 of
    the repository, or modlib-setup\_common.ps1 next to this file, downloaded from GitHub while the repository (and its
    ModLib submodule) is not cloned yet (install.ps1 on a new machine).
    Here: the repository URLs, the submodules.

    Keep this file ASCII-only: Windows PowerShell 5.1 reads BOM-less scripts as ANSI.
#>

$script:ModLibSetupRaw = 'https://raw.githubusercontent.com/4azuo/GuiGuBaHuang-ModLib/main/scripts/setup'

# Folder of the setup scripts of ModLib: the submodule of the repository, else modlib-setup\ next to this file
# (downloaded: _common.ps1, 00-install-dependencies.ps1).
function Get-ModLibSetupDir([string]$ScriptDir) {
    $inRepo = Join-Path $ScriptDir '..\..\GuiGuBaHuang-ModLib\scripts\setup'
    if (Test-Path (Join-Path $inRepo '_common.ps1')) { return (Resolve-Path $inRepo).Path }
    $local = Join-Path $ScriptDir 'modlib-setup'
    if (-not (Test-Path $local)) { New-Item -ItemType Directory -Path $local | Out-Null }
    foreach ($name in '_common.ps1', '00-install-dependencies.ps1') {
        $file = Join-Path $local $name
        if (-not (Test-Path $file)) {
            Write-Host "Downloading ModLib setup script $name ..." -ForegroundColor Cyan
            [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor 3072
            (New-Object Net.WebClient).DownloadFile("$script:ModLibSetupRaw/$name", $file)
        }
    }
    return (Resolve-Path $local).Path
}

. (Join-Path (Get-ModLibSetupDir $PSScriptRoot) '_common.ps1')

$script:RepoUrlDefault       = 'https://github.com/4azuo/GuiGuBaHuang-MyriadRaces.git'
$script:DefaultRepoPath      = 'C:\git\GuiGuBaHuang-MyriadRaces'

# ---------------------------------------------------------------- submodules

# are Git LFS files of this repository: git lfs must be installed before the clone.
function Initialize-Submodules([string]$RepoPath) {
    $ErrorActionPreference = 'Continue'
    # the direct submodules only (ModLib, Dao of Creation, Taoist), not their own submodules
    git -C $RepoPath submodule update --init
    if (-not (Test-Path (Join-Path $RepoPath 'GuiGuBaHuang-ModLib\ModLib\ModLib.csproj'))) {
        Write-Warn 'ModLib is not ready: git submodule update --init GuiGuBaHuang-ModLib'
        return $false
    }
    $dll = Join-Path $RepoPath '3849553033\CodeArtifacts\MonoMod.Utils.dll'
    if (-not ((Test-Path $dll) -and (Get-Item $dll).Length -gt 10000)) { git -C $RepoPath lfs pull }
    if ((Test-Path $dll) -and (Get-Item $dll).Length -gt 10000) { Write-Ok 'Submodule and LFS files ready'; return $true }
    Write-Warn "$dll missing or a Git LFS pointer (git lfs install; git lfs pull)"
    return $false
}
