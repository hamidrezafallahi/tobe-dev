# Gate A/B/C/D ops — automated verification (dev/CI)
# Run from repo root: ./scripts/gate-ops-verify.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "== Gate A ops (P012) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateAOpsTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Gate B ops (P032 field proxy) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateBIntegrationTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Gate C ops (P052 learning loop) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateCIntegrationTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Gate D ops (P068 billing pilot) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateDIntegrationTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== P083 field Join success (20 internal sessions) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FieldSessionJoinTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Gate E ops (P084 Join>=95% + mute/kick) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateEIntegrationTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Gate F checklist (P100 — public claim withheld) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter GateFTests --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Full backend suite =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== Frontend build =="
Push-Location FrontEnd
npm run build
$fe = $LASTEXITCODE
Pop-Location
if ($fe -ne 0) { exit $fe }

Write-Host ""
Write-Host "GATE_OPS_OK - see GATE_A.md / GATE_B.md / GATE_C.md / GATE_D.md / FIELD_P083.md / GATE_E.md / GATE_F.md (public claim withheld)."
