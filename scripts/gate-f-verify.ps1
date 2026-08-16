# P100 — Gate F checklist (automated). Public claim stays withheld.
# Run from repo root: ./scripts/gate-f-verify.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "== P100 Gate F checklist (public claim withheld) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateFTests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== P099 freeze still holds =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FreezeP099Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== P098 nine-step regression =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter PilotP098Tests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "P100_GATE_F_CHECKLIST_OK - public claim withheld until PILOT_P098.md field table is signed."
