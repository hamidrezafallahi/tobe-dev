#requires -Version 5.1
<#
.SYNOPSIS
Build and push production images locally, then invoke the existing VPS deploy.sh.
.EXAMPLE
.\release.ps1 -Target all -Plan
#>
[CmdletBinding()]
param(
    [ValidateSet('all', 'backend', 'frontend')][string]$Target = 'all',
    [string]$EnvFile = (Join-Path $PSScriptRoot '.env'),
    [ValidatePattern('^[0-9a-f]{40,64}$')][string]$Tag,
    [switch]$Plan,
    [switch]$PushOnly,
    [switch]$DeployOnly
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PushOnly -and $DeployOnly) { throw 'Choose PushOnly or DeployOnly, not both.' }

function Read-ReleaseEnvironment([string]$Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Environment file missing: $Path" }
    $values = @{}
    foreach ($line in [IO.File]::ReadAllLines((Resolve-Path -LiteralPath $Path).Path)) {
        if ($line -match '^\s*(#|$)') { continue }
        if ($line -notmatch '^\s*(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=(.*)$') { throw 'Invalid .env assignment. Use NAME=value, one assignment per line.' }
        $name = $Matches[1]; $value = $Matches[2].Trim()
        if ($value.StartsWith('"') -or $value.StartsWith("'")) {
            if ($value.Length -lt 2 -or $value[$value.Length - 1] -ne $value[0]) { throw "Unclosed quoted value for $name." }
            $value = $value.Substring(1, $value.Length - 2)
        }
        # Literal values: never execute .env as PowerShell or expand $variables.
        $values[$name] = $value
    }
    return $values
}
function Required([hashtable]$Values, [string]$Name) {
    if (!$Values.ContainsKey($Name) -or [string]::IsNullOrWhiteSpace($Values[$Name])) { throw "Set $Name in .env." }
    return [string]$Values[$Name]
}
function Run-Docker([string[]]$Arguments) {
    & docker @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Docker command failed: $($Arguments[0]) (exit $LASTEXITCODE). Deployment stopped." }
}
$values = Read-ReleaseEnvironment $EnvFile
$dockerUser = Required $values 'DOCKER_USERNAME'
if ($dockerUser -notmatch '^[a-z0-9][a-z0-9_-]*$') { throw 'Invalid DOCKER_USERNAME.' }
$platform = if ($values.ContainsKey('RELEASE_PLATFORM')) { $values['RELEASE_PLATFORM'] } else { 'linux/amd64' }
if ($platform -notin @('linux/amd64', 'linux/arm64')) { throw 'RELEASE_PLATFORM must be linux/amd64 or linux/arm64.' }
$services = if ($Target -eq 'all') { @('backend', 'frontend') } else { @($Target) }
$sshHost = $null; $sshUser = $null; $sshPassword = $null; $sshPort = 22
if (!$PushOnly) {
    $sshHost = Required $values 'RELEASE_SSH_HOST'
    $sshUser = Required $values 'RELEASE_SSH_USER'
    $sshPassword = Required $values 'RELEASE_SSH_PASSWORD'
    if ($values.ContainsKey('RELEASE_SSH_PORT')) {
        if (![int]::TryParse($values['RELEASE_SSH_PORT'], [ref]$sshPort) -or $sshPort -lt 1 -or $sshPort -gt 65535) { throw 'RELEASE_SSH_PORT must be 1..65535.' }
    }
    if ($sshHost -notmatch '^[A-Za-z0-9.:-]+$' -or $sshUser -notmatch '^[A-Za-z0-9_.-]+$') { throw 'Invalid SSH host/user.' }
}
Push-Location $PSScriptRoot
try {
    $head = (& git rev-parse HEAD | Out-String).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Run this script from a Git checkout with a commit.' }
    if (!$Tag) { $Tag = $head }
    if (!$DeployOnly -and $Tag -ne $head) { throw 'Build tags must match the current full Git SHA.' }
    $dirty = @(& git status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect Git status.' }
    if (!$DeployOnly -and $dirty.Count -gt 0) {
        if (!$Plan) { throw 'Commit the intended changes before building immutable SHA-tagged images. Nothing was built or deployed.' }
        Write-Warning 'Working tree has uncommitted changes. A real build requires a clean working tree.'
    }
    $site = $null; $siteName = $null
    if (!$DeployOnly -and $services -contains 'frontend') {
        $site = Required $values 'RELEASE_SITE_URL'
        $siteName = if ($values.ContainsKey('RELEASE_SITE_NAME')) { $values['RELEASE_SITE_NAME'] } else { 'TOBE' }
        $uri = $null
        if (![Uri]::TryCreate($site, [UriKind]::Absolute, [ref]$uri) -or $uri.Scheme -ne 'https' -or $uri.UserInfo) { throw 'RELEASE_SITE_URL must be the public production HTTPS URL.' }
    }
    Write-Host "Release: $Target @ $Tag ($platform)"
    foreach ($service in $services) { Write-Host "Image: ${dockerUser}/institute-${service}:$Tag" }
    if (!$PushOnly) { Write-Host "Deploy: ${sshUser}@${sshHost}:$sshPort -> /opt/tobe-prod/deploy.sh $Target $Tag" }
    if ($Plan) { Write-Host 'Plan only: no Docker build/login/push, SSH connection or server changes.'; return }
    if (!$PushOnly) {
        if (!(Get-Module -ListAvailable Posh-SSH)) { throw 'Install once: Install-Module Posh-SSH -Scope CurrentUser -Repository PSGallery' }
        Import-Module Posh-SSH -ErrorAction Stop
    }
    if (!$DeployOnly) {
        $engineOs = (& docker info --format '{{.OSType}}' | Out-String).Trim()
        if ($LASTEXITCODE -ne 0 -or $engineOs -ne 'linux') { throw 'Start Docker Desktop with Linux containers before releasing.' }
        Run-Docker -Arguments @('buildx', 'version')
        if ($values.ContainsKey('DOCKERHUB_TOKEN') -and $values['DOCKERHUB_TOKEN']) {
            $values['DOCKERHUB_TOKEN'] | & docker login --username $dockerUser --password-stdin
            if ($LASTEXITCODE -ne 0) { throw 'Docker Hub login failed.' }
        }
        # Build every selected image successfully before pushing either one.
        foreach ($service in $services) {
            $folder = if ($service -eq 'backend') { 'BackEnd' } else { 'FrontEnd' }
            $argsForDocker = @('buildx', 'build', '--platform', $platform, '--load', '--provenance=false', '--sbom=false',
                '--file', "$folder/Dockerfile.prod", '--tag', "${dockerUser}/institute-${service}:$Tag")
            if ($service -eq 'frontend') {
                $argsForDocker += @('--build-arg', "NEXT_PUBLIC_SITE_URL=$site", '--build-arg', "NEXT_PUBLIC_SITE_NAME=$siteName", '--build-arg', 'INTERNAL_SERVER_SIDE_API_URL=http://backend:8080')
            }
            Run-Docker ($argsForDocker + @($folder))
        }
        foreach ($service in $services) { Run-Docker -Arguments @('push', "${dockerUser}/institute-${service}:$Tag") }
    }
    if (!$PushOnly) {
        $credential = New-Object System.Management.Automation.PSCredential($sshUser, (ConvertTo-SecureString $sshPassword -AsPlainText -Force))
        $session = $null
        try {
            # Prompt to trust a new host fingerprint; never bypass host-key checking.
            $session = New-SSHSession -ComputerName $sshHost -Port $sshPort -Credential $credential -ConnectionTimeout 30 -ErrorAction Stop
            $remote = "set -eu; cd /opt/tobe-prod; test -f deploy.sh; sed -i 's/\r$//' deploy.sh; chmod +x deploy.sh; ./deploy.sh $Target $Tag"
            $result = Invoke-SSHCommand -SSHSession $session -Command $remote -TimeOut 1800 -ErrorAction Stop
            $result.Output | ForEach-Object { Write-Host $_ }
            if ($result.ExitStatus -ne 0) {
                $result.Error | ForEach-Object { Write-Host $_ }
                throw "Remote deploy failed (exit $($result.ExitStatus)). Inspect /opt/tobe-prod/logs/deploy.log. Rollback is manual."
            }
        }
        finally { if ($null -ne $session) { Remove-SSHSession -SSHSession $session | Out-Null } }
    }
    Write-Host 'Release completed successfully.'
}
finally { Pop-Location }
