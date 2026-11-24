param(
    [string]$SqlServer = '',
    [string]$Database = 'HUMANAID_Development',
    [string]$GrantAdminEmail = ''
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if ([string]::IsNullOrWhiteSpace($SqlServer)) {
    $express = Get-Service -Name 'MSSQL$SQLEXPRESS' -ErrorAction SilentlyContinue
    $default = Get-Service -Name 'MSSQLSERVER' -ErrorAction SilentlyContinue
    if ($express.Status -eq 'Running') {
        $SqlServer = '.\SQLEXPRESS'
    } elseif ($default.Status -eq 'Running') {
        $SqlServer = 'localhost'
    } else {
        throw 'No running local SQL Server instance was found. Start SQL Server or pass its instance name with -SqlServer.'
    }
}

$settingsDirectory = Join-Path $env:LOCALAPPDATA 'HUMANAID'
$keyFile = Join-Path $settingsDirectory 'development-signing-key.txt'
New-Item -ItemType Directory -Force $settingsDirectory | Out-Null
if (!(Test-Path $keyFile)) {
    $bytes = New-Object byte[] 48
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($bytes) } finally { $generator.Dispose() }
    [IO.File]::WriteAllText($keyFile, [Convert]::ToBase64String($bytes))
}
$env:Jwt__Key = [IO.File]::ReadAllText($keyFile).Trim()
$env:Jwt__Issuer = 'HUMANAID-Development'
$env:Jwt__Audience = 'HUMANAID-Development'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = "Server=$SqlServer;Database=$Database;Integrated Security=True;TrustServerCertificate=True"
$env:Operations__MigrateOnStartup = 'true'
$env:Operations__GrantAdminEmail = $GrantAdminEmail
$env:DemoMode = 'false'

Push-Location frontend
try {
    & npm.cmd ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency installation failed.' }
    & npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
} finally { Pop-Location }
Copy-Item frontend/dist/* backend/wwwroot -Recurse -Force
Write-Host 'Website address: http://localhost:5110'
Write-Host "SQL Server: $SqlServer | Database: $Database"
Write-Host 'Keep this window open. Open the address after Now listening appears.'
& dotnet run --project backend/HumanitarianCrisis.Api.csproj -c Release --no-launch-profile -- --urls http://localhost:5110
if ($LASTEXITCODE -ne 0) { throw 'Backend did not start. Copy the first error shown above.' }
