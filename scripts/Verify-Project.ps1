param([switch]$SkipFrontend)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$null = Get-Command dotnet -ErrorAction Stop
$env:Logging__EventLog__LogLevel__Default = 'None'
Write-Host 'Running isolated backend checks. These tests do not use the running website database.'
# Debug output avoids rebuilding the Release executable used by START-WEBSITE.cmd.
& dotnet test tests/HumanitarianCrisis.Api.Tests/HumanitarianCrisis.Api.Tests.csproj -c Debug `
    --logger 'trx;LogFileName=backend-verification.trx' --results-directory TestResults
if ($LASTEXITCODE -ne 0) { throw 'Backend checks failed. See TestResults/backend-verification.trx.' }
if (!$SkipFrontend) {
    $null = Get-Command npm.cmd -ErrorAction Stop
    Push-Location frontend
    try {
        if (!(Test-Path -LiteralPath node_modules -PathType Container)) {
            & npm.cmd ci --no-audit --no-fund
            if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency installation failed.' }
        }
        & npm.cmd run lint
        if ($LASTEXITCODE -ne 0) { throw 'Frontend lint failed.' }
        & npm.cmd test
        if ($LASTEXITCODE -ne 0) { throw 'Frontend tests failed.' }
        & npm.cmd run build
        if ($LASTEXITCODE -ne 0) { throw 'Frontend production build failed.' }
    } finally { Pop-Location }
}
Write-Host 'Automated checks passed. This does not verify live SMS, road routes, or every browser workflow.'
Write-Host 'Backend evidence: TestResults/backend-verification.trx (ignored by Git).'
