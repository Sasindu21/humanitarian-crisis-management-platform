<#
.SYNOPSIS
  Builds a production release of HUMANAID into a folder, without changing the working tree.

.DESCRIPTION
  1. Builds the React frontend (npm ci + vite build).
  2. Publishes the ASP.NET Core API in Release mode.
  3. Replaces the published wwwroot with the fresh frontend build.
  4. Generates an idempotent SQL migration script for the database administrator.
  5. Writes a SHA-256 manifest of every file.

  The output contains no secrets: configure the server with environment variables
  (see docs/DEPLOYMENT.md). appsettings.Development.json is excluded.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Publish-Release.ps1 -Output D:\HUMANAID-Release
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Output
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'backend\HumanitarianCrisis.Api.csproj'
$frontend = Join-Path $root 'frontend'

if (Test-Path $Output) {
    if (Get-ChildItem $Output -Force | Select-Object -First 1) { throw "$Output is not empty. Choose a new folder so no existing files are overwritten." }
}
$app = Join-Path $Output 'app'
$database = Join-Path $Output 'database'
New-Item -ItemType Directory -Force $app, $database | Out-Null

Write-Host '1/5 Building the frontend...'
Push-Location $frontend
try {
    & npm.cmd ci --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    & npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'The frontend build failed.' }
}
finally { Pop-Location }

Write-Host '2/5 Publishing the API (Release)...'
& dotnet publish $project -c Release -o $app --nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

Write-Host '3/5 Installing the fresh frontend build...'
$webRoot = Join-Path $app 'wwwroot'
if (Test-Path $webRoot) { Remove-Item -Recurse -Force $webRoot }
Copy-Item -Recurse (Join-Path $frontend 'dist') $webRoot
Get-ChildItem $app -Filter 'appsettings.Development.json' | Remove-Item -Force

Write-Host '4/5 Generating the idempotent database migration script...'
& dotnet ef migrations script --idempotent --project $project --output (Join-Path $database 'migrate-idempotent.sql') --no-build --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Generating the migration script failed.' }

Write-Host '5/5 Writing the SHA-256 manifest...'
$manifest = Get-ChildItem $Output -Recurse -File | Sort-Object FullName | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.FullName.Substring($Output.Length).TrimStart('\', '/').Replace('\', '/')
}
$manifest | Set-Content (Join-Path $Output 'SHA256SUMS.txt') -Encoding ascii
$commit = (& git -C $root rev-parse HEAD).Trim()
"HUMANAID release built from commit $commit on $((Get-Date).ToUniversalTime().ToString('u'))" |
    Set-Content (Join-Path $Output 'RELEASE.txt') -Encoding ascii

Write-Host "Release ready in $Output. Configure secrets with environment variables before starting (docs/DEPLOYMENT.md)."
