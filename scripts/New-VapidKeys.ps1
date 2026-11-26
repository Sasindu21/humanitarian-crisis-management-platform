<#
.SYNOPSIS
  Creates a VAPID key pair for HUMANAID browser push notifications without displaying the private key.

.DESCRIPTION
  Development (default): stores Push:Subject, Push:PublicKey and Push:PrivateKey in the backend's
  .NET user secrets (outside the repository). Production: writes an environment file for the
  hosting platform's secret store; protect or delete that file after importing it.

  Rotating keys invalidates every existing browser subscription, so existing keys are kept unless
  -Force is given.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\New-VapidKeys.ps1 -Subject mailto:operations@your-organisation.org

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\New-VapidKeys.ps1 -Subject https://humanaid.example.org -EnvironmentFile C:\secure\humanaid-push.env
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^(mailto:[^@\s]+@[^@\s]+|https://\S+)$')]
    [string]$Subject,
    [string]$EnvironmentFile,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '..\backend\HumanitarianCrisis.Api.csproj'

function ConvertTo-Base64Url([byte[]]$bytes) {
    [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

if (-not $EnvironmentFile -and -not $Force) {
    $existing = & dotnet user-secrets list --project $project 2>$null | Where-Object { $_ -like 'Push:PrivateKey = *' }
    if ($existing) {
        Write-Host 'VAPID keys are already configured in user secrets. Use -Force to rotate them (all devices must then turn push on again).'
        exit 0
    }
}

$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
    $parameters = $key.ExportParameters($true)
    $publicKey = ConvertTo-Base64Url ([byte[]](@(4) + $parameters.Q.X + $parameters.Q.Y))
    $privateKey = ConvertTo-Base64Url $parameters.D
    [Array]::Clear($parameters.D, 0, $parameters.D.Length)
}
finally {
    $key.Dispose()
}

if ($EnvironmentFile) {
    if ((Test-Path $EnvironmentFile) -and -not $Force) { throw "$EnvironmentFile already exists. Use -Force to overwrite it." }
    @("Push__Subject=$Subject", "Push__PublicKey=$publicKey", "Push__PrivateKey=$privateKey") |
        Set-Content -Path $EnvironmentFile -Encoding ascii
    Write-Host "Wrote the VAPID settings to $EnvironmentFile. Import them into the hosting secret store, then protect or delete the file."
}
else {
    # Merge into the user-secrets file directly so the private key never appears on a command line.
    $secretsId = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.UserSecretsId | Where-Object { $_ } | Select-Object -First 1
    if (-not $secretsId) { throw 'The backend project has no UserSecretsId.' }
    $folder = Join-Path $env:APPDATA "Microsoft\UserSecrets\$secretsId"
    $file = Join-Path $folder 'secrets.json'
    New-Item -ItemType Directory -Force $folder | Out-Null
    $secrets = [ordered]@{}
    if (Test-Path $file) {
        (Get-Content $file -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $secrets[$_.Name] = $_.Value }
    }
    $secrets['Push:Subject'] = $Subject
    $secrets['Push:PublicKey'] = $publicKey
    $secrets['Push:PrivateKey'] = $privateKey
    $temporary = "$file.tmp"
    $secrets | ConvertTo-Json | Set-Content -Path $temporary -Encoding utf8
    Move-Item -Force $temporary $file
    Write-Host 'Stored Push:Subject, Push:PublicKey and Push:PrivateKey in the backend user secrets.'
}
$privateKey = $null
Write-Host "Public key (safe to share): $publicKey"
Write-Host 'Restart the website for the change to take effect.'
