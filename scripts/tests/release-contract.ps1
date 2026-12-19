#requires -Version 5.1
# Offline contract: substitutes Docker/Git/SSH; never connects, builds, pushes or commits.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$releaseScript = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'release.ps1'
$fixtureEnv = Join-Path ([IO.Path]::GetTempPath()) ('tobe-release-test-' + [guid]::NewGuid().ToString('N') + '.env')
$global:TobeReleaseFixture = @{ Calls = [Collections.Generic.List[string]]::new(); Fail = ''; Dirty = $false; RemoteExit = 0 }
function git {
    $global:LASTEXITCODE = 0
    if ($args[0] -eq 'rev-parse') { return ('a' * 40) }
    if ($args[0] -eq 'status' -and $global:TobeReleaseFixture.Dirty) { return ' M fixture.txt' }
}
function docker {
    $global:TobeReleaseFixture.Calls.Add('docker ' + ($args -join ' '))
    $global:LASTEXITCODE = if ($global:TobeReleaseFixture.Fail -eq $args[0]) { 1 } else { 0 }
    if ($args[0] -eq 'info') { return 'linux' }
}
function Import-Module { param($Name, $ErrorAction) }
function Get-Module { param($Name, [switch]$ListAvailable) return [pscustomobject]@{ Name = 'Posh-SSH' } }
function New-SSHSession {
    param($ComputerName, $Port, $Credential, $ConnectionTimeout, $ErrorAction)
    if ($Credential.GetNetworkCredential().Password -cne 'literal-$-#-password') { throw 'Literal password parsing failed.' }
    $global:TobeReleaseFixture.Calls.Add('ssh connect')
    return [pscustomobject]@{ SessionId = 99 }
}
function Invoke-SSHCommand {
    param($SSHSession, $Command, $TimeOut, $ErrorAction)
    $global:TobeReleaseFixture.Calls.Add('ssh ' + $Command)
    return [pscustomobject]@{ Output = @('fixture deployment'); Error = @(); ExitStatus = $global:TobeReleaseFixture.RemoteExit }
}
function Remove-SSHSession { param($SSHSession) $global:TobeReleaseFixture.Calls.Add('ssh disconnect') }
function Check([bool]$Condition, [string]$Message) { if (!$Condition) { throw $Message } }
try {
    @('DOCKER_USERNAME=fixtureuser','RELEASE_SSH_HOST=203.0.113.10','RELEASE_SSH_PORT=2222',
        'RELEASE_SSH_USER=deploy','RELEASE_SSH_PASSWORD=''literal-$-#-password''',
        'RELEASE_SITE_URL=https://example.test','RELEASE_SITE_NAME=Fixture') | Set-Content -LiteralPath $fixtureEnv
    & $releaseScript -EnvFile $fixtureEnv -Plan
    Check ($global:TobeReleaseFixture.Calls.Count -eq 0) 'Plan invoked an external operation.'
    & $releaseScript -EnvFile $fixtureEnv
    $calls = $global:TobeReleaseFixture.Calls
    Check (@($calls | Where-Object { $_ -like 'docker buildx build*' }).Count -eq 2) 'Expected two builds.'
    Check (@($calls | Where-Object { $_ -like 'docker push*' }).Count -eq 2) 'Expected two pushes.'
    Check ($calls.IndexOf('ssh connect') -gt $calls.IndexOf('docker push fixtureuser/institute-frontend:' + ('a' * 40))) 'SSH ran before pushes.'
    Check ($calls[$calls.Count - 1] -eq 'ssh disconnect') 'SSH not cleaned up.'
    foreach ($failure in @('buildx', 'push')) {
        $calls.Clear(); $global:TobeReleaseFixture.Fail = $failure; $failed = $false
        try { & $releaseScript -EnvFile $fixtureEnv } catch { $failed = $true }
        Check $failed "Expected $failure failure."
        Check (!$calls.Contains('ssh connect')) 'Connected after Docker failure.'
        if ($failure -eq 'buildx') { Check (@($calls | Where-Object { $_ -like 'docker push*' }).Count -eq 0) 'Pushed after build failure.' }
    }
    $global:TobeReleaseFixture.Fail = ''; $calls.Clear()
    & $releaseScript -EnvFile $fixtureEnv -Target frontend -PushOnly
    Check (!$calls.Contains('ssh connect')) 'PushOnly connected to server.'
    $calls.Clear(); $global:TobeReleaseFixture.RemoteExit = 1; $failed = $false
    try { & $releaseScript -EnvFile $fixtureEnv -Target backend -DeployOnly -Tag ('b' * 40) } catch { $failed = $true }
    Check $failed 'Remote failure was ignored.'
    Check (@($calls | Where-Object { $_ -like 'docker *' }).Count -eq 0) 'DeployOnly built images.'
    Check ($calls[$calls.Count - 1] -eq 'ssh disconnect') 'Failed SSH was not cleaned up.'
    $calls.Clear(); $global:TobeReleaseFixture.Dirty = $true; $failed = $false
    try { & $releaseScript -EnvFile $fixtureEnv } catch { $failed = $true }
    Check ($failed -and $calls.Count -eq 0) 'Dirty checkout started release operations.'
    Write-Host 'PASS: offline release order, literal secrets, plan, failure stops, push/deploy-only and cleanup.'
}
finally { Remove-Item -LiteralPath $fixtureEnv; Remove-Variable TobeReleaseFixture -Scope Global }
