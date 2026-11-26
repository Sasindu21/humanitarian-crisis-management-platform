param(
    [string]$SqlServer = '',
    [string]$Database = 'HUMANAID_FinalIntegration_20261124',
    [string]$GrantAdminEmail = ''
)
$ErrorActionPreference = 'Stop'
if (Get-NetTCPConnection -State Listen -LocalPort 5110 -ErrorAction SilentlyContinue) {
    throw 'Stop the running HUMANAID website with Ctrl+C before starting email setup.'
}
Write-Host 'Gmail setup for this run only. Use a Google app password, not your normal Gmail password.'
Write-Host 'Enter credentials only in this window. They will not be written into your project.'
try {
    & (Join-Path $PSScriptRoot 'Configure-Smtp.ps1') -FrontendOrigin 'http://localhost:5110'
    & (Join-Path $PSScriptRoot 'Start-Website.ps1') -SqlServer $SqlServer -Database $Database `
        -GrantAdminEmail $GrantAdminEmail -EnableEmail
} finally {
    $env:Email__Smtp__Password = $null
}
