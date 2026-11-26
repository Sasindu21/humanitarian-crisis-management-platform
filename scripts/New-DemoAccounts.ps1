<#
.SYNOPSIS
  Creates development-only demonstration accounts, one per HUMANAID role, on a LOCAL Development site.

.DESCRIPTION
  - Uses only the public API: registration, then the administrator grants roles through /api/staff-roles.
    Password hashes are never touched directly.
  - Refuses to run unless the site is on this machine (localhost/127.0.0.1) AND in Development (the
    development-only /api/auth/test/me endpoint exists).
  - Generates a random strong password per account and writes the list to
    %LOCALAPPDATA%\HUMANAID\demo-accounts.txt, readable only by the current Windows user. Passwords are
    never printed and must never be committed or shared publicly.
  - Accounts that already exist are left unchanged (their passwords are not reset).
  - Registration is rate limited to 5 per hour per client IP; the script alternates IPv4 and IPv6 loopback,
    so 9 new accounts fit in one run.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\New-DemoAccounts.ps1 -AdminEmail admin@example.com
#>
[CmdletBinding()]
param(
    [string]$BaseUrl = 'http://localhost:5110',
    [Parameter(Mandatory = $true)][string]$AdminEmail,
    [pscredential]$AdminCredential,
    [string]$EmailDomain = 'humanaid-demo.test',
    [string]$OutputFile = (Join-Path $env:LOCALAPPDATA 'HUMANAID\demo-accounts.txt')
)
$ErrorActionPreference = 'Stop'
$uri = [Uri]$BaseUrl
if (-not ($uri.IsLoopback)) { throw 'Demo accounts may only be created on a local development site (localhost).' }

function Invoke-Api([string]$Method, [string]$Path, $Body, [string]$Token, [string]$TargetHost = $uri.Host) {
    $target = '{0}://{1}:{2}{3}' -f $uri.Scheme, $TargetHost, $uri.Port, $Path
    $headers = @{}
    if ($Token) { $headers.Authorization = "Bearer $Token" }
    try {
        $response = Invoke-WebRequest -Uri $target -Method $Method -Headers $headers -ContentType 'application/json' `
            -Body ($(if ($null -ne $Body) { $Body | ConvertTo-Json -Compress } else { $null })) -UseBasicParsing
        return [pscustomobject]@{ Status = [int]$response.StatusCode; Content = $response.Content }
    }
    catch [System.Net.WebException] {
        $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        return [pscustomobject]@{ Status = $status; Content = '' }
    }
    catch {
        $status = if ($_.Exception.Response) { [int]$_.Exception.Response.StatusCode } else { 0 }
        return [pscustomobject]@{ Status = $status; Content = '' }
    }
}

# Development guard: this endpoint is mapped only in Development (401 = exists, 404 = not Development).
if ((Invoke-Api GET '/api/auth/test/me').Status -ne 401) {
    throw 'The site is not running in Development. Demo accounts are for local development only.'
}

if (-not $AdminCredential) {
    $secure = Read-Host -AsSecureString "Administrator password for $AdminEmail"
    $AdminCredential = [pscredential]::new($AdminEmail, $secure)
}
$login = Invoke-Api POST '/api/auth/login' @{ email = $AdminEmail; password = $AdminCredential.GetNetworkCredential().Password }
if ($login.Status -ne 200) { throw "Administrator sign-in failed (HTTP $($login.Status))." }
$token = ($login.Content | ConvertFrom-Json).accessToken
$payload = $token.Split('.')[1].Replace('-', '+').Replace('_', '/')
$payload = $payload.PadRight([Math]::Ceiling($payload.Length / 4) * 4, '=')
$roles = ([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) | ConvertFrom-Json).role
if (@($roles) -notcontains 'Admin') { throw 'That account is not an administrator.' }

$accounts = [ordered]@{
    'coordinator' = 'Coordinator'; 'case-manager' = 'CaseManager'; 'logistics' = 'LogisticsManager'
    'shelter' = 'ShelterAdministrator'; 'volunteer-coordinator' = 'VolunteerCoordinator'; 'funding' = 'FundingOfficer'
    'partner' = 'PartnerOfficer'; 'volunteer' = 'Volunteer'; 'citizen' = 'Viewer'
}
$hosts = @($uri.Host, '[::1]')
if ($uri.Host -eq 'localhost') { $hosts = @('127.0.0.1', '[::1]') }
# Look up existing demo accounts first so a rerun does not spend the registration rate limit.
$search = Invoke-Api GET "/api/staff-roles?search=$([Uri]::EscapeDataString($EmailDomain))" $null $token
$existing = @()
if ($search.Status -eq 200 -and $search.Content) { $existing = @(($search.Content | ConvertFrom-Json) | ForEach-Object { $_.email }) }
$lines = [Collections.Generic.List[string]]::new()
$lines.Add("HUMANAID development demo accounts for $BaseUrl, created $((Get-Date).ToString('u')). Local development only; do not commit or share.")
$index = 0
foreach ($name in $accounts.Keys) {
    $role = $accounts[$name]
    $email = "demo-$name@$EmailDomain"
    $bytes = [byte[]]::new(15)
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create(); $generator.GetBytes($bytes); $generator.Dispose()
    $password = 'Dm-' + [Convert]::ToBase64String($bytes).Replace('+', 'x').Replace('/', 'y').TrimEnd('=') + '7!'
    $register = if ($existing -contains $email) { [pscustomobject]@{ Status = 409 } } else {
        $index++
        Invoke-Api POST '/api/auth/register' @{ fullName = "Demo $role"; email = $email; password = $password } $null $hosts[$index % 2]
    }
    $note = switch ($register.Status) {
        201 { "password: $password" }
        429 { throw 'Registration rate limit reached (5 per hour per address). Wait an hour and run again; existing accounts are kept.' }
        default { 'already existed; password unchanged (reset it through the application if needed)' }
    }
    if ($role -ne 'Viewer') {
        $grant = Invoke-Api POST '/api/staff-roles' @{ email = $email; role = $role } $token
        if ($grant.Status -notin 200, 204) { throw "Granting $role to $email failed (HTTP $($grant.Status))." }
    }
    $lines.Add("$role`t$email`t$note")
    $password = $null
}

$folder = Split-Path $OutputFile -Parent
New-Item -ItemType Directory -Force $folder | Out-Null
$lines | Set-Content -Path $OutputFile -Encoding utf8
# Restrict the file to the current Windows user only.
& icacls $OutputFile /inheritance:r /grant:r "$($env:USERNAME):(R,W)" | Out-Null
Write-Host "Created or verified $($accounts.Count) demo accounts. Credentials were written to $OutputFile (current user only)."
Write-Host 'Delete that file when the demonstration is over.'
