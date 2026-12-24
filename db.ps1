# Runs a PostgreSQL server just for this project, on port 5433.
#   .\db.ps1 start | stop | status
# It accepts connections from this computer only, without a password: development data only.
param([ValidateSet('start', 'stop', 'status')][string]$Action = 'start')

$bin = if ($env:PGBIN) { $env:PGBIN } else { 'C:\Program Files\PostgreSQL\18\bin' }
$data = Join-Path $PSScriptRoot '.pgdata'
$log = Join-Path $PSScriptRoot '.pg.log'

if ($Action -ne 'start') { & "$bin\pg_ctl.exe" -D $data $Action; exit $LASTEXITCODE }

if (-not (Test-Path (Join-Path $data 'PG_VERSION'))) {
    & "$bin\initdb.exe" -D $data -U meetplanner -A trust -E UTF8 --locale=C
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Add-Content (Join-Path $data 'postgresql.conf') "`nlisten_addresses = '127.0.0.1'`nport = 5433" -Encoding ascii
}
& "$bin\pg_ctl.exe" -D $data status | Out-Null
if ($LASTEXITCODE -eq 0) { Write-Host 'Already running on port 5433.'; exit 0 }
& "$bin\pg_ctl.exe" -D $data -l $log -w start
exit $LASTEXITCODE
