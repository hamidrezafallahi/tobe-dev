# P083 — internal field Join success + network checklist (dev/CI)
# Run from repo root: ./scripts/field-p083-verify.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

Write-Host "== P083 FieldSessionJoinTests (20 sessions) =="
dotnet test BackEnd/Tests/LanguageInstitute.Tests.csproj --filter FieldSessionJoinTests
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "== P083 room capacity UI smoke (network checklist related P082) =="
Push-Location FrontEnd
node scripts/room-capacity-ui-smoke.mjs
$cap = $LASTEXITCODE
Pop-Location
if ($cap -ne 0) { exit $cap }

Write-Host ""
Write-Host "FIELD_P083_OK - see FIELD_P083.md Join success report + network checklist."
Write-Host "Gate E (P084) is separate — mute/kick + >=95% field sign-off."
