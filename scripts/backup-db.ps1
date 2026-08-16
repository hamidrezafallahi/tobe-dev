# P092 — dump PostgreSQL from a Docker container (binary-safe via docker cp).
# Run from repo root: ./scripts/backup-db.ps1
param(
    [string]$Container = "institute-postgres-dev",
    [string]$Database = "LanguageInstituteDb",
    [string]$User = "postgres",
    [string]$OutDir = "",
    [switch]$IncludeUploads,
    [string]$UploadsVolume = "institute_uploads",
    [int]$Keep = 14
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $root "backups"
}
if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir | Out-Null
}

docker inspect $Container 1>$null 2>$null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Container '$Container' not found. Start compose or pass -Container."
    exit 1
}

$stamp = (Get-Date).ToUniversalTime().ToString("yyyyMMdd-HHmmss")
$dumpName = "{0}-{1}.dump" -f $Database, $stamp
$dumpPath = Join-Path $OutDir $dumpName
$remoteDump = "/tmp/li-backup.dump"

Write-Host "== pg_dump -Fc $Database from $Container =="
docker exec $Container pg_dump -U $User -Fc -d $Database -f $remoteDump
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker cp "${Container}:${remoteDump}" $dumpPath
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

docker exec $Container rm -f $remoteDump | Out-Null
Write-Host "Wrote $dumpPath"

if ($IncludeUploads) {
    $tarName = "uploads-{0}.tar.gz" -f $stamp
    $tarPath = Join-Path $OutDir $tarName
    $tarLinux = "/backup/$tarName" -replace "\\", "/"
    Write-Host "== uploads volume $UploadsVolume =="
    docker run --rm -v "${UploadsVolume}:/data:ro" -v "${OutDir}:/backup" alpine:3.20 `
        tar czf $tarLinux -C /data .
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host "Wrote $tarPath"
}

if ($Keep -gt 0) {
    $all = @(Get-ChildItem -Path $OutDir -Filter "*.dump" | Sort-Object LastWriteTimeUtc)
    if ($all.Count -gt $Keep) {
        $old = $all | Select-Object -First ($all.Count - $Keep)
        foreach ($f in $old) {
            Remove-Item -LiteralPath $f.FullName -Force
            Write-Host "Pruned $($f.Name)"
        }
    }
}

Write-Host "BACKUP_OK $dumpName"
