<#
.SYNOPSIS
    Renders the preview images of Myriad Races from marketing/preview/preview.html (Edge headless, 2x pixels), as the
    previews of Dao of Creation and Taoist (GuiGuBaHuang-DaoOfCreation/marketing/preview):
    - 3849553033/ModProject/SteamImg/Preview.png      square 1024 x 1024 (Steam Workshop preview)
    - 3849553033/ModProject/ModProjectPreview.png     banner 1092 x 300 (title of the mod in the game's mod list)
.EXAMPLE
    .\marketing\preview\render.ps1
#>
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
if (-not (Test-Path $edge)) { $edge = "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe" }
$page = ([Uri](Join-Path $PSScriptRoot 'preview.html')).AbsoluteUri
$proj = Join-Path $repo '3849553033\ModProject'
foreach ($k in @(@{ kind = 'square'; w = 512; h = 512; out = 'SteamImg\Preview.png' }, @{ kind = 'banner'; w = 546; h = 150; out = 'ModProjectPreview.png' })) {
    $out = Join-Path $proj $k.out
    New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
    Remove-Item $out -ErrorAction SilentlyContinue
    & $edge --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=2 "--window-size=$($k.w),$($k.h)" "--screenshot=$out" "$page`?kind=$($k.kind)" 2>$null | Out-Null
    # Edge writes the screenshot after it returns: wait for the file
    for ($i = 0; $i -lt 50 -and -not (Test-Path $out); $i++) { Start-Sleep -Milliseconds 200 }
    Start-Sleep -Milliseconds 300
    Write-Host "$($k.kind) -> $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
}
