# Temporary verification script written by Claude. Safe to delete.
$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$logs = Join-Path $root "_claude_logs"
New-Item -ItemType Directory -Force -Path $logs | Out-Null
Set-Location (Join-Path $root "BackEnd")
"start $(Get-Date -Format o)" | Out-File "$logs\status.txt"
dotnet --version *> "$logs\dotnet_version.txt"
dotnet build LanguageInstitute.sln -nologo -v q *> "$logs\build.txt"
"build exit $LASTEXITCODE" | Out-File -Append "$logs\status.txt"
if (-not (Test-Path "Infrastructure\Persistence\Migrations\*_PublicSite.cs")) {
  dotnet ef --version *> "$logs\ef_version.txt"
  dotnet ef migrations add PublicSite --project Infrastructure --startup-project Api --output-dir Persistence/Migrations --no-build *> "$logs\migration.txt"
  "migration exit $LASTEXITCODE" | Out-File -Append "$logs\status.txt"
}
dotnet test Tests\LanguageInstitute.Tests.csproj -nologo --logger "console;verbosity=minimal" *> "$logs\test.txt"
"test exit $LASTEXITCODE" | Out-File -Append "$logs\status.txt"
Set-Location (Join-Path $root "FrontEnd")
npm install --no-audit --no-fund *> "$logs\npm_install.txt"
"npm install exit $LASTEXITCODE" | Out-File -Append "$logs\status.txt"
npm run build *> "$logs\next_build.txt"
"next build exit $LASTEXITCODE" | Out-File -Append "$logs\status.txt"
"done $(Get-Date -Format o)" | Out-File -Append "$logs\status.txt"
