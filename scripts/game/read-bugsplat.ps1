<#
.SYNOPSIS
    Lists the error reports of the mod in BugSplat (read only).

.DESCRIPTION
    The database comes from 3849553033/ModProject/ModConf/crash_reports.json ("Database"). The OAuth client of
    BugSplat (Settings > Integrations > OAuth2 clients of the database) comes from the user environment variables
    BUGSPLAT_<DATABASE>_CLIENT_ID and BUGSPLAT_<DATABASE>_CLIENT_SECRET (the database name in capitals, "-" as "_":
    BUGSPLAT_MYRIADRACES_GGBH_CLIENT_ID). Never writes the secret anywhere.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\game\read-bugsplat.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\game\read-bugsplat.ps1 -Id 12 -Out logs\bugsplat
#>
param(
    [int]$PageSize = 50,
    # one report: its details (callstack, attachments list) as JSON
    [int]$Id = 0,
    # folder to write the JSON answers into (optional)
    [string]$Out = ''
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$conf = Get-Content -Raw (Join-Path $repo '3849553033\ModProject\ModConf\crash_reports.json') | ConvertFrom-Json
$db = $conf.Database
$var = 'BUGSPLAT_' + ($db.ToUpperInvariant() -replace '[^A-Z0-9]', '_')
function Get-Var([string]$name) {
    $v = [Environment]::GetEnvironmentVariable($name, 'Process')
    if (-not $v) { $v = [Environment]::GetEnvironmentVariable($name, 'User') }
    if (-not $v) { $v = [Environment]::GetEnvironmentVariable($name, 'Machine') }
    return $v
}
$clientId = Get-Var "${var}_CLIENT_ID"
$secret = Get-Var "${var}_CLIENT_SECRET"
if (-not $clientId -or -not $secret) { throw "Set ${var}_CLIENT_ID and ${var}_CLIENT_SECRET (OAuth client of the database $db)" }

$tok = Invoke-RestMethod -Method Post -Uri 'https://app.bugsplat.com/oauth2/authorize' -ContentType 'application/x-www-form-urlencoded' `
    -Body @{ grant_type = 'client_credentials'; client_id = $clientId; client_secret = $secret; scope = 'restricted' }
$headers = @{ Authorization = "$($tok.token_type) $($tok.access_token)" }

if ($Out) { New-Item -ItemType Directory -Path $Out -Force | Out-Null }
if ($Id -gt 0) {
    $r = Invoke-RestMethod -Headers $headers -Uri "https://app.bugsplat.com/api/crash/data?database=$db&id=$Id"
    $json = $r | ConvertTo-Json -Depth 8
    if ($Out) { Set-Content -Path (Join-Path $Out "crash-$Id.json") -Value $json -Encoding UTF8 }
    $json
    return
}
$r = Invoke-RestMethod -Headers $headers -Uri "https://app.bugsplat.com/api/crashes?database=$db&pageSize=$PageSize"
if ($Out) { Set-Content -Path (Join-Path $Out 'crashes.json') -Value ($r | ConvertTo-Json -Depth 8) -Encoding UTF8 }
$rows = @($r.rows)
Write-Host "BugSplat $db : $($rows.Count) report(s) (page of $PageSize)"
foreach ($c in $rows) {
    "{0,6}  {1}  {2}  {3}  {4}" -f $c.id, $c.crashTime, $c.appVersion, $c.stackKeyId, ($c.stackKey -replace '\s+', ' ')
}
