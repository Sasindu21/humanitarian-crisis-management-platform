param(
    [string]$SqlServer = '',
    [string]$Database = 'HumanitarianCrisisDB',
    [string]$GrantAdminEmail = '',
    # Keep SMTP and Twilio settings from User Secrets or scripts/Configure-Smtp.ps1 and
    # scripts/Configure-Twilio.ps1, so real email (password reset and opted-in case notices) and SMS
    # can be tested. Off by default so a local run never sends email or SMS unexpectedly.
    [switch]$EnableMessaging
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if ($Database -ne 'HumanitarianCrisisDB') {
    throw 'This launcher is restricted to the verified HUMANAID database HumanitarianCrisisDB.'
}

# The previous native 0xC00000FD failure occurred during system-wide virtual-memory exhaustion
# (SQL error 701, DWM/NVIDIA failures and Windows low-memory warnings). Refuse to add another
# process when the workstation is already critically constrained; this is not a substitute for
# capacity planning or a correctly sized page file on the host.
$operatingSystem = Get-CimInstance Win32_OperatingSystem
$freePhysicalMb = [math]::Floor($operatingSystem.FreePhysicalMemory / 1024)
$freeVirtualMb = [math]::Floor($operatingSystem.FreeVirtualMemory / 1024)
if ($freePhysicalMb -lt 512 -or $freeVirtualMb -lt 1024) {
    throw "Insufficient free memory to start HUMANAID safely (physical: ${freePhysicalMb} MB; virtual: ${freeVirtualMb} MB). Close memory-heavy applications or correct the page-file configuration, then retry."
}
Write-Host "Memory preflight: ${freePhysicalMb} MB physical and ${freeVirtualMb} MB virtual available."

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
    throw 'sqlcmd is required to verify the SQL Server database before startup.'
}
$databaseState = & $sqlcmd.Source -S $SqlServer -E -d master -h -1 -W -b `
    -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$Database') IS NULL THEN 'MISSING' ELSE 'READY' END"
if ($LASTEXITCODE -ne 0 -or (($databaseState -join '').Trim() -ne 'READY')) {
    throw "The database $Database is not available on SQL Server '$SqlServer'. It will not be created or replaced by this launcher."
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
Set-Item -Path 'Env:Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command' -Value 'Warning'
if ($EnableMessaging) {
    if (!$env:PasswordReset__FrontendOrigin) { $env:PasswordReset__FrontendOrigin = 'http://localhost:5110' }
    Write-Host 'Messaging enabled: configured SMTP or SMS providers may send real messages to opted-in accounts.'
} else {
    $env:PasswordReset__FrontendOrigin = ''
    $env:Email__Smtp__Host = ''
    $env:Email__Smtp__Username = ''
    $env:Email__Smtp__Password = ''
    $env:Email__Smtp__Sender = ''
    $env:Sms__Provider = 'Disabled'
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
    # Every Vite output chunk is content-hashed (Name-hash.js/css); prune all superseded chunks,
    # not only the entry bundle, so lazily loaded page chunks do not accumulate in wwwroot.
    $_.Name -match '^[A-Za-z0-9_.-]+-[A-Za-z0-9_-]{8}\.(js|css)$' -and
    $_.Name -notin $currentAssetNames
}
foreach ($file in $staleBundles) {
    Remove-Item -LiteralPath $file.FullName -Force
}

Write-Host 'Website address: http://localhost:5110'
Write-Host "SQL Server: $SqlServer | Database: $Database"
if ($EnableMessaging) {
    Write-Host 'Email and SMS delivery use the configured providers (opted-in accounts only).'
} else {
    Write-Host 'Email (including password recovery) and SMS delivery are disabled for this run. Use -EnableMessaging to test them.'
}
Write-Host 'Keep this window open and open the address after Now listening appears.'
& dotnet run --project backend/HumanitarianCrisis.Api.csproj -c Release --no-launch-profile -- --urls http://localhost:5110
if ($LASTEXITCODE -ne 0) { throw "Backend process exited with code $LASTEXITCODE." }
