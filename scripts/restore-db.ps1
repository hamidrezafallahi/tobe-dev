# P092 — restore PostgreSQL from a pg_dump -Fc file (DESTRUCTIVE).
# Requires -Force. Run from repo root.
param(
    [Parameter(Mandatory = $true)]
    [string]$DumpFile,
    [string]$Container = "institute-postgres-dev",
    [string]$Database = "LanguageInstituteDb",
    [string]$User = "postgres",
    [string]$UploadsArchive = "",
    [string]$UploadsVolume = "institute_uploads",
    [switch]$Force,
    [switch]$RestartBackend,
    [string]$BackendContainer = "institute-backend-dev"
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Force) {
    Write-Host "Refusing to restore without -Force (this drops database '$Database')."
    exit 1
}

if (-not (Test-Path -LiteralPath $DumpFile)) {
    Write-Host "Dump file not found: $DumpFile"
    exit 1
}
$DumpFile = (Resolve-Path -LiteralPath $DumpFile).Path

docker inspect $Container 1>$null 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Container '$Container' not found."
    exit 1
}

if ($RestartBackend) {
    Write-Host "== stop $BackendContainer =="
    docker stop $BackendContainer | Out-Null
}

$remoteDump = "/tmp/li-restore.dump"
Write-Host "== copy dump into $Container =="
docker cp $DumpFile "${Container}:${remoteDump}"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== terminate sessions on $Database =="
$termSql = "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$Database' AND pid <> pg_backend_pid();"
docker exec $Container psql -U $User -d postgres -c $termSql | Out-Null

Write-Host "== dropdb / createdb / pg_restore =="
docker exec $Container dropdb -U $User --if-exists $Database
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker exec $Container createdb -U $User $Database
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
docker exec $Container pg_restore -U $User --no-owner --dbname=$Database $remoteDump
$restoreExit = $LASTEXITCODE
docker exec $Container rm -f $remoteDump | Out-Null
if ($restoreExit -ne 0) { exit $restoreExit }

if (-not [string]::IsNullOrWhiteSpace($UploadsArchive)) {
    if (-not (Test-Path -LiteralPath $UploadsArchive)) {
        Write-Host "Uploads archive not found: $UploadsArchive"
        exit 1
    }
    $UploadsArchive = (Resolve-Path -LiteralPath $UploadsArchive).Path
    $archiveDir = Split-Path -Parent $UploadsArchive
    $archiveName = Split-Path -Leaf $UploadsArchive
    Write-Host "== restore uploads $UploadsVolume =="
    docker run --rm -v "${UploadsVolume}:/data" -v "${archiveDir}:/backup:ro" alpine:3.20 `
        sh -c "rm -rf /data/* /data/.[!.]* ; tar xzf /backup/$archiveName -C /data"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if ($RestartBackend) {
    Write-Host "== start $BackendContainer =="
    docker start $BackendContainer | Out-Null
}

Write-Host "RESTORE_OK $Database from $DumpFile"
