param(
    [string]$SqlServer = '',
    [string]$Database = 'HUMANAID_FinalIntegration_20261124',
    [string]$GrantAdminEmail = '',
    [switch]$EnableEmail
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if ($Database -ne 'HUMANAID_FinalIntegration_20261124') {
    throw 'This integration launcher is restricted to the verified isolated database HUMANAID_FinalIntegration_20261124.'
}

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

$sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
if (-not $sqlcmd) {
    throw 'sqlcmd is required to verify the isolated SQL Server database before startup.'
}
$databaseState = & $sqlcmd.Source -S $SqlServer -E -d master -h -1 -W -b `
    -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$Database') IS NULL THEN 'MISSING' ELSE 'READY' END"
if ($LASTEXITCODE -ne 0 -or (($databaseState -join '').Trim() -ne 'READY')) {
    throw "The isolated database $Database is not available on SQL Server '$SqlServer'. It will not be created or replaced by this launcher."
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
$env:ConnectionStrings__DefaultConnection = "Server=$SqlServer;Database=$Database;Integrated Security=True;Encrypt=True;TrustServerCertificate=True"
$env:Operations__MigrateOnStartup = 'true'
$env:Operations__GrantAdminEmail = $GrantAdminEmail
$env:DemoMode = 'false'
if (!$EnableEmail) {
    $env:PasswordReset__FrontendOrigin = ''
    $env:Email__Smtp__Host = ''
    $env:Email__Smtp__Username = ''
    $env:Email__Smtp__Password = ''
    $env:Email__Smtp__Sender = ''
}

$listener = Get-NetTCPConnection -State Listen -LocalPort 5110 -ErrorAction SilentlyContinue
if ($listener) {
    throw 'Port 5110 is already in use. Stop the existing listener before starting HUMANAID.'
}

Push-Location frontend
try {
    & npm.cmd ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency installation failed.' }
    & npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
} finally { Pop-Location }

$frontendOutput = Join-Path $PSScriptRoot '..\frontend\dist'
$webRoot = Join-Path $PSScriptRoot '..\backend\wwwroot'
$indexPath = Join-Path $frontendOutput 'index.html'
if (!(Test-Path $indexPath)) { throw 'Frontend build did not produce frontend/dist/index.html.' }

$indexContents = [IO.File]::ReadAllText($indexPath)
$assetReferences = [regex]::Matches($indexContents, '(?:src|href)=["''](?<path>/assets/[^"'']+)["'']')
if ($assetReferences.Count -eq 0) { throw 'Built frontend index does not reference any production assets.' }
foreach ($reference in $assetReferences) {
    $relativeAsset = $reference.Groups['path'].Value.TrimStart('/').Replace('/', [IO.Path]::DirectorySeparatorChar)
    if (!(Test-Path (Join-Path $frontendOutput $relativeAsset))) {
        throw "Built frontend references a missing asset: $relativeAsset"
    }
}

$sourceAssets = Join-Path $frontendOutput 'assets'
$targetAssets = Join-Path $webRoot 'assets'
if (!(Test-Path $sourceAssets)) { throw 'Frontend build did not produce frontend/dist/assets.' }
New-Item -ItemType Directory -Force $targetAssets | Out-Null
foreach ($file in Get-ChildItem $sourceAssets -File) {
    Copy-Item $file.FullName (Join-Path $targetAssets $file.Name) -Force
}
foreach ($file in Get-ChildItem $frontendOutput -File | Where-Object Name -ne 'index.html') {
    Copy-Item $file.FullName (Join-Path $webRoot $file.Name) -Force
}
$deployedIndex = Join-Path $webRoot 'index.html'
$normalizedIndex = $indexContents.Replace("`r`n", "`n").Replace("`r", "`n")
[IO.File]::WriteAllText($deployedIndex, $normalizedIndex, [Text.UTF8Encoding]::new($false))

$currentAssetNames = @((Get-ChildItem $sourceAssets -File).Name)
$staleBundles = Get-ChildItem $targetAssets -File | Where-Object {
    $_.Name -match '^(index|LocationPage)-[A-Za-z0-9_-]+\.(js|css)$' -and
    $_.Name -notin $currentAssetNames
}
foreach ($file in $staleBundles) {
    Remove-Item -LiteralPath $file.FullName -Force
}

Write-Host 'Website address: http://localhost:5110'
Write-Host "SQL Server: $SqlServer | Database: $Database"
if ($EnableEmail) {
    Write-Host 'Email settings enabled. Delivery still requires valid SMTP credentials and recipient opt-in.'
} else {
    Write-Host 'Email delivery disabled. Use START-WEBSITE-WITH-GMAIL.cmd to configure Gmail for this run.'
}
Write-Host 'Keep this window open and open the address after Now listening appears.'
& dotnet run --project backend/HumanitarianCrisis.Api.csproj -c Release --no-launch-profile -- --urls http://localhost:5110
if ($LASTEXITCODE -ne 0) { throw "Backend process exited with code $LASTEXITCODE." }
