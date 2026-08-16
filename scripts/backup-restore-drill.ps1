# P092 — practiced restore on a throwaway Postgres container (does NOT touch institute-postgres-dev).
# Run from repo root: ./scripts/backup-restore-drill.ps1
# Exit 2 = Docker daemon unavailable.
param(
    [string]$Image = "postgres:16-alpine"
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Get-DockerExit {
    param([string[]]$DockerArgs)
    $out = & docker @DockerArgs 2>&1 | Out-String
    return @{ Code = $LASTEXITCODE; Text = $out }
}

$info = Get-DockerExit -DockerArgs @("info", "--format", "{{.ServerVersion}}")
if ($info.Code -ne 0) {
    Write-Host "DOCKER_UNAVAILABLE - start Docker Desktop and re-run this drill."
    exit 2
}

$container = "li-p092-drill-" + [guid]::NewGuid().ToString("N").Substring(0, 12)
$user = "postgres"
$db = "drill"
$password = "postgres"
$work = Join-Path $root "backups"
if (-not (Test-Path $work)) {
    New-Item -ItemType Directory -Path $work | Out-Null
}
$dumpPath = Join-Path $work "p092-drill.dump"
$marker = "p092-marker-" + [guid]::NewGuid().ToString("N")

function Invoke-Docker {
    param([string[]]$DockerArgs)
    $result = Get-DockerExit -DockerArgs $DockerArgs
    if ($result.Code -ne 0) {
        throw "docker $($DockerArgs -join ' ') failed with exit $($result.Code)`n$($result.Text)"
    }
    return $result.Text
}

function Wait-Postgres {
    $deadline = (Get-Date).AddSeconds(120)
    do {
        $ready = Get-DockerExit -DockerArgs @("exec", $container, "psql", "-U", $user, "-d", $db, "-Atc", "SELECT 1;")
        if ($ready.Code -eq 0 -and $ready.Text.Trim() -eq "1") { return }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $deadline)
    throw "Postgres in $container did not become ready."
}

$failed = $false
try {
    Get-DockerExit -DockerArgs @("rm", "-f", $container) | Out-Null
    Write-Host "== start throwaway $Image as $container =="
    Invoke-Docker -DockerArgs @("run", "-d", "--name", $container, "-e", "POSTGRES_PASSWORD=$password", "-e", "POSTGRES_DB=$db", $Image) | Out-Null

    Wait-Postgres

    Write-Host "== seed marker =="
    Invoke-Docker -DockerArgs @("exec", $container, "psql", "-U", $user, "-d", $db, "-c", "CREATE TABLE p092_marker(id int PRIMARY KEY, note text NOT NULL); INSERT INTO p092_marker(id, note) VALUES (1, '$marker');") | Out-Null

    Write-Host "== pg_dump -Fc =="
    Invoke-Docker -DockerArgs @("exec", $container, "pg_dump", "-U", $user, "-Fc", "-d", $db, "-f", "/tmp/li-backup.dump") | Out-Null
    Invoke-Docker -DockerArgs @("cp", "${container}:/tmp/li-backup.dump", $dumpPath) | Out-Null

    Write-Host "== mutate (simulate data loss) =="
    Invoke-Docker -DockerArgs @("exec", $container, "psql", "-U", $user, "-d", $db, "-c", "UPDATE p092_marker SET note = 'MUTATED';") | Out-Null

    Write-Host "== dropdb / createdb / pg_restore =="
    Invoke-Docker -DockerArgs @("exec", $container, "dropdb", "-U", $user, "--if-exists", $db) | Out-Null
    Invoke-Docker -DockerArgs @("exec", $container, "createdb", "-U", $user, $db) | Out-Null
    Invoke-Docker -DockerArgs @("cp", $dumpPath, "${container}:/tmp/li-restore.dump") | Out-Null
    Invoke-Docker -DockerArgs @("exec", $container, "pg_restore", "-U", $user, "--no-owner", "--dbname=$db", "/tmp/li-restore.dump") | Out-Null

    Write-Host "== verify marker =="
    $verify = Get-DockerExit -DockerArgs @("exec", $container, "psql", "-U", $user, "-d", $db, "-Atc", "SELECT note FROM p092_marker WHERE id = 1;")
    if ($verify.Code -ne 0) { throw "verify query failed`n$($verify.Text)" }
    $note = $verify.Text.Trim()
    if ($note -ne $marker) {
        throw "Restore did not recover marker. expected='$marker' actual='$note'"
    }

    Write-Host "P092_BACKUP_RESTORE_OK marker recovered from dump"
}
catch {
    $failed = $true
    Write-Error $_
}
finally {
    Get-DockerExit -DockerArgs @("rm", "-f", $container) | Out-Null
    if (Test-Path -LiteralPath $dumpPath) {
        Remove-Item -LiteralPath $dumpPath -Force -ErrorAction SilentlyContinue
    }
}

if ($failed) { exit 1 }
exit 0
