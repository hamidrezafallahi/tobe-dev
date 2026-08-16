# P098 — 3-class PRODUCT §8 pilot (automated proxy)
# Run from repo root: ./scripts/pilot-p098-verify.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "== P098 three-class PRODUCT nine-step pilot =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "P098_PILOT_OK - see PILOT_P098.md (automated). Field 3-class sign-off is still ops."
