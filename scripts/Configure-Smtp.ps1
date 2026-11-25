<#
.SYNOPSIS
Privately configures Gmail SMTP for the current PowerShell session.
.DESCRIPTION
Generate your own Google app password first. The password is read with a
hidden prompt and is never accepted as a command-line argument or printed.
Use -Persist to also save development settings in .NET User Secrets, outside
the project. User Secrets are for development and are not encrypted.
#>
[CmdletBinding()]
param(
    [string]$FrontendOrigin = 'http://localhost:5110',
    [switch]$Persist
)

$ErrorActionPreference = 'Stop'
$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'backend/HumanitarianCrisis.Api.csproj'
$origin = $null
if (![Uri]::TryCreate($FrontendOrigin, [UriKind]::Absolute, [ref]$origin) -or
    $origin.Scheme -notin @('http', 'https') -or
    ($origin.Scheme -eq 'http' -and !$origin.IsLoopback) -or
    $origin.UserInfo -or $origin.Query -or $origin.Fragment -or
    $origin.AbsolutePath -ne '/') {
    throw 'FrontendOrigin must be an HTTPS origin, or an HTTP loopback origin for local development, without a path, credentials, query, or fragment.'
}
if (!(Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw 'The HUMANAID backend project could not be found.'
}
if ($Persist) { $null = Get-Command dotnet -ErrorAction Stop }

$securePassword = $null
$password = $null
$settings = $null
$json = $null
try {
    $email = (Read-Host 'Enter the HUMANAID Gmail address').Trim()
    try { $address = [System.Net.Mail.MailAddress]::new($email) }
    catch { throw 'Enter a valid Gmail address.' }
    if ($address.Address -ne $email -or
        $address.Host -notin @('gmail.com', 'googlemail.com')) {
        throw 'Enter a Gmail address only, without a display name.'
    }
    $securePassword = Read-Host 'Enter the Google app password (hidden)' -AsSecureString
    $password = [System.Net.NetworkCredential]::new('', $securePassword).Password -replace '\s', ''
    if ($password -cnotmatch '^[A-Za-z0-9]{16}$') {
        throw 'A Google app password must contain 16 letters or digits after removing spaces. Generate it in your Google account; do not use your normal Google password.'
    }

    $settings = @{
        'Email:Smtp:Host' = 'smtp.gmail.com'
        'Email:Smtp:Port' = '587'
        'Email:Smtp:Username' = $email
        'Email:Smtp:Password' = $password
        'Email:Smtp:Sender' = $email
        'PasswordReset:FrontendOrigin' = $origin.GetLeftPart([UriPartial]::Authority)
    }
    if ($Persist) {
        # Send JSON through stdin: the password is never a process argument,
        # shell-history entry, source file, or temporary file.
        $json = $settings | ConvertTo-Json -Compress
        $json | & dotnet user-secrets set --project $projectPath 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw 'Saving development User Secrets failed. SMTP configuration was not applied to this session.'
        }
    }
    foreach ($entry in $settings.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable(
            ($entry.Key -replace ':', '__'), $entry.Value, 'Process')
    }

    Write-Host 'SMTP host: smtp.gmail.com | Port: 587 | Encryption: STARTTLS'
    Write-Host 'Sender address: CONFIGURED | App password: CONFIGURED'
    Write-Host "Password reset origin: $($settings['PasswordReset:FrontendOrigin'])"
    if ($Persist) {
        Write-Host 'Development settings saved outside the project in .NET User Secrets.'
    } else {
        Write-Host 'Session settings applied. Start the backend from this same PowerShell window.'
    }
    Write-Host 'No email was sent. Configuration does not verify Google authentication.'
} finally {
    if ($null -ne $settings) { $settings.Clear() }
    $json = $null
    $password = $null
    if ($null -ne $securePassword) { $securePassword.Dispose() }
}
