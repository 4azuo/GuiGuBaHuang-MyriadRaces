<#
.SYNOPSIS
    One-shot setup for GuiGuBaHuang-MyriadRaces.
.DESCRIPTION
    Steps (each can be skipped):
      1. 00-install-dependencies.ps1   install tools (needs Administrator)           [ModLib]
      2. 01-clone-repository.ps1       clone repo + submodules (skipped if repo exists)
      3. 02-configure-settings.ps1     write local paths into settings.json files     [ModLib]
      4. 04-verify-environment.ps1     check everything                               [ModLib]
    [ModLib]: shared setup scripts of GuiGuBaHuang-ModLib\scripts\setup (downloaded to modlib-setup\ next to this file
    while the repository is not cloned yet).

    Where is the repository?
      - -RepoPath given           -> that folder (cloned there if it does not exist)
      - run from <repo>\scripts\setup -> that repo (no clone)
      - otherwise                 -> C:\git\GuiGuBaHuang-MyriadRaces

    Running from a standalone download: only install.ps1 is required; missing
    helper scripts are downloaded from GitHub next to it.
.EXAMPLE
    .\install.ps1
.EXAMPLE
    .\install.ps1 -RepoPath D:\dev\GuiGuBaHuang-MyriadRaces -Yes
.EXAMPLE
    # inside an existing clone, no admin, just configure + verify
    .\scripts\setup\install.ps1 -SkipDependencies -Yes
#>

[CmdletBinding()]
param(
    [string]$RepoPath,
    [string]$RepoUrl = 'https://github.com/4azuo/GuiGuBaHuang-MyriadRaces.git',
    [string]$ArchivePath,
    [switch]$Yes,
    [switch]$SkipCheckpoint,
    [switch]$SkipDependencies,
    [switch]$SkipStar,
    [switch]$SkipExtract,
    [switch]$SkipConfigure,
    [switch]$SkipVerify,
    [switch]$OpenAll
)

$ErrorActionPreference = 'Stop'
$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }

# ---- bootstrap: download helper scripts when install.ps1 was downloaded alone
$rawBase = 'https://raw.githubusercontent.com/4azuo/GuiGuBaHuang-MyriadRaces/main/scripts/setup'
foreach ($name in '_common.ps1', '01-clone-repository.ps1') {
    $local = Join-Path $scriptDir $name
    if (-not (Test-Path $local)) {
        Write-Host "Downloading $name ..." -ForegroundColor Cyan
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor 3072
        (New-Object Net.WebClient).DownloadFile("$rawBase/$name", $local)
    }
}
. (Join-Path $scriptDir '_common.ps1')
if ($Yes) { $Global:SetupAssumeYes = $true }

# ---- where is the repo?
$insideRepo = Get-RepoRootFromScript $scriptDir
if (-not $RepoPath) { $RepoPath = if ($insideRepo) { $insideRepo } else { $DefaultRepoPath } }
$RepoPath = [IO.Path]::GetFullPath($RepoPath)

Write-Title 'GuiGuBaHuang-MyriadRaces - Full Installation'
Write-Info "Repository folder: $RepoPath"
if (Test-RepoRoot $RepoPath) { Write-Info '(existing repository - clone step will be skipped)' }

$warnings = New-Object System.Collections.Generic.List[string]
$startTime = Get-Date

function Invoke-SetupScript([string]$Path, [hashtable]$Arguments) {
    if (-not (Test-Path $Path)) { throw "Script not found: $Path" }
    $global:LASTEXITCODE = 0
    & $Path @Arguments
    return $LASTEXITCODE
}

try {
    # ---- admin / restore point
    if (-not $SkipDependencies) {
        if (-not (Test-IsAdmin)) {
            Write-Err 'Installing dependencies needs Administrator.'
            Write-Info 'Either open "Terminal (Admin)" and run again, or install the tools yourself'
            Write-Info 'and run:  .\install.ps1 -SkipDependencies'
            exit 1
        }
        if (-not $SkipCheckpoint -and (Confirm-Choice 'Create a Windows System Restore Point first?' $false)) {
            try {
                Enable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction SilentlyContinue | Out-Null
                Checkpoint-Computer -Description "GuiGuBaHuang-MyriadRaces setup $(Get-Date -Format 'yyyy-MM-dd HH:mm')" -RestorePointType MODIFY_SETTINGS
                Write-Ok 'Restore point created'
            }
            catch { $warnings.Add("Restore point not created: $($_.Exception.Message)"); Write-Warn $warnings[-1] }
        }
    }

    # ---- 1. dependencies
    Write-Title 'Step 1/4 - Dependencies'
    if ($SkipDependencies) { Write-Info 'Skipped (-SkipDependencies)' }
    else {
        $code = Invoke-SetupScript (Join-Path (Get-ModLibSetupDir $scriptDir) '00-install-dependencies.ps1') @{}
        if ($code -ne 0) { throw 'Dependency installation failed' }
        Update-SessionPath
    }

    # ---- 2. repository
    Write-Title 'Step 2/4 - Repository'
    $cloneArgs = @{ RepoPath = $RepoPath; RepoUrl = $RepoUrl; SkipStar = $SkipStar; NoExplorer = $true; Yes = $Yes }
    $cloneScript = Join-Path $scriptDir '01-clone-repository.ps1'
    $code = Invoke-SetupScript $cloneScript $cloneArgs
    if ($code -ne 0) { throw 'Repository step failed' }

    # use the scripts from the repository itself from here on
    $setupDir = Join-Path $RepoPath 'scripts\setup'
    $modLibSetupDir = Join-Path $RepoPath 'GuiGuBaHuang-ModLib\scripts\setup'

    # ---- 3. settings
    Write-Title 'Step 3/4 - Settings'
    if ($SkipConfigure) { Write-Info 'Skipped (-SkipConfigure)' }
    else {
        $code = Invoke-SetupScript (Join-Path $modLibSetupDir '02-configure-settings.ps1') @{ RepoPath = $RepoPath; Yes = $Yes; OpenFiles = $OpenAll }
        if ($code -ne 0) { $warnings.Add('Settings were not configured') }
    }

    # ---- 5. verify
    Write-Title 'Step 4/4 - Verify'
    if ($SkipVerify) { Write-Info 'Skipped (-SkipVerify)' }
    else {
        $code = Invoke-SetupScript (Join-Path $modLibSetupDir '04-verify-environment.ps1') @{ RepoPath = $RepoPath }
        if ($code -ne 0) { $warnings.Add('Verification found problems - see the FAIL lines above') }
    }
}
catch {
    Write-Err "Installation stopped: $($_.Exception.Message)"
    Write-Info 'Fix the problem and run install.ps1 again (finished steps are detected and skipped),'
    Write-Info 'or run the steps one by one - see INSTALLATION.md.'
    exit 1
}

$duration = (Get-Date) - $startTime
Write-Title 'Installation finished'
Write-Info ('Time: {0:mm\:ss}' -f $duration)
Write-Info "Repository: $RepoPath"
if ($warnings.Count -gt 0) {
    Write-Host ''
    foreach ($w in $warnings) { Write-Warn $w }
}
Write-Host ''
Write-Info 'Next steps:'
Write-Info "  1. Open a NEW terminal, then: cd `"$RepoPath`""
Write-Info '  2. Build:  powershell -NoProfile -ExecutionPolicy Bypass -File .\3849553033\scripts\build-project.ps1'
Write-Info '  3. Read GuiGuBaHuang-ModLib\docs\guide\00-Getting-Started.md'
exit 0
