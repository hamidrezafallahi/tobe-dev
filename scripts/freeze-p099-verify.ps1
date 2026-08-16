# P099 — feature freeze + Sev-1/Sev-2 inventory (automated)
# Run from repo root: ./scripts/freeze-p099-verify.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "== P099 freeze document + Staff create-user Sev-2 =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FreezeP099Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== P098 nine-step regression (must stay green under freeze) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "P099_FREEZE_OK - see FREEZE_P099.md. Gate F (P100) is still out of scope."
