# Gate A/B/C ops — automated verification (dev/CI)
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
Write-Host "GATE_OPS_OK - see GATE_A.md / GATE_B.md / GATE_C.md sign-off sections."
