<#
.SYNOPSIS
    Renders the pictures of the window where the player chooses a race (RaceChoiceWindow) from
    marketing/race-cards/cards.html (Edge headless) into 3849553033/ModProject/ModImg: race_<id>.jpg (420 x 640) and
    race_back.jpg (1600 x 940). Python with Pillow makes the JPEG files.
.EXAMPLE
    .\marketing\race-cards\render.ps1
    .\marketing\race-cards\render.ps1 -Only dragon,back
#>
param([string[]]$Only = @('human', 'demon', 'devil', 'spirit', 'dragon', 'ghost', 'back'))
$ErrorActionPreference = 'Stop'
$Only = $Only -split ','   # powershell -File gives the list as one text
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
if (-not (Test-Path $edge)) { $edge = "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe" }
$page = ([Uri](Join-Path $PSScriptRoot 'cards.html')).AbsoluteUri
$img = Join-Path $repo '3849553033\ModProject\ModImg'
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('race-cards-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    foreach ($k in $Only) {
        $size = if ($k -eq 'back') { '1600,940' } else { '420,640' }
        $png = Join-Path $tmp "$k.png"
        & $edge --headless=new --disable-gpu --hide-scrollbars --force-device-scale-factor=1 "--window-size=$size" "--screenshot=$png" "$page`?k=$k" 2>$null | Out-Null
        # Edge writes the screenshot after it returns: wait for the file
        for ($i = 0; $i -lt 75 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 200 }
        Start-Sleep -Milliseconds 300
        $out = Join-Path $img "race_$k.jpg"
        python -c "import sys; from PIL import Image; Image.open(sys.argv[1]).convert('RGB').save(sys.argv[2], quality=88, optimize=True)" $png $out
        if ($LASTEXITCODE -ne 0) { throw "race_$k.jpg not written" }
        Write-Host "$k -> $out ($([math]::Round((Get-Item $out).Length / 1KB)) KB)"
    }
}
finally { Remove-Item -Recurse -Force $tmp }
