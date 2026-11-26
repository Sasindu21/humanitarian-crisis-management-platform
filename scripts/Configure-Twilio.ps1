<#
.SYNOPSIS
Privately configures Twilio SMS for HUMANAID development.
.DESCRIPTION
Reads the Twilio Account SID and sender number, and the Auth Token with a hidden
prompt. The token is never accepted as a command-line argument, printed, written
to a file in the project, or placed in shell history.

By default the settings apply only to this PowerShell session: start the backend
from the same window. Use -Persist to also save them in .NET User Secrets (outside
the project; development only, not encrypted). Production hosts should use
environment variables or a secret store instead (see docs/DEPLOYMENT.md).

No SMS is sent. Twilio trial accounts can only text numbers verified in the
Twilio console.
#>
[CmdletBinding()]
param(
    [switch]$Persist
)

$ErrorActionPreference = 'Stop'
$projectPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'backend/HumanitarianCrisis.Api.csproj'
if (!(Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw 'The HUMANAID backend project could not be found.'
}
if ($Persist) { $null = Get-Command dotnet -ErrorAction Stop }

$secureToken = $null
$token = $null
$settings = $null
$json = $null
try {
    $sid = (Read-Host 'Enter the Twilio Account SID (starts with AC)').Trim()
    if ($sid -cnotmatch '^AC[0-9a-f]{32}$') {
        throw 'A Twilio Account SID is "AC" followed by 32 lower-case hexadecimal characters.'
    }
    $from = (Read-Host 'Enter the Twilio sender number in E.164 format (for example +15005550006)').Trim()
    if ($from -notmatch '^\+[1-9][0-9]{7,14}$') {
        throw 'The sender number must be in E.164 format: + followed by 8 to 15 digits.'
    }
    $secureToken = Read-Host 'Enter the Twilio Auth Token (hidden)' -AsSecureString
    $token = [System.Net.NetworkCredential]::new('', $secureToken).Password.Trim()
    if ($token -cnotmatch '^[0-9a-f]{32}$') {
        throw 'A Twilio Auth Token is 32 lower-case hexadecimal characters.'
    }

    $settings = @{
        'Sms:Provider' = 'Twilio'
        'Sms:Twilio:AccountSid' = $sid
        'Sms:Twilio:AuthToken' = $token
        'Sms:Twilio:FromNumber' = $from
    }
    if ($Persist) {
        # Send JSON through stdin: the token is never a process argument or temporary file.
        $json = $settings | ConvertTo-Json -Compress
        $json | & dotnet user-secrets set --project $projectPath 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw 'Saving development User Secrets failed. Twilio configuration was not applied to this session.'
        }
    }
    foreach ($entry in $settings.GetEnumerator()) {
        [Environment]::SetEnvironmentVariable(($entry.Key -replace ':', '__'), $entry.Value, 'Process')
    }

    Write-Host 'SMS provider: Twilio | Account SID: CONFIGURED | Auth Token: CONFIGURED | Sender: CONFIGURED'
    if ($Persist) {
        Write-Host 'Development settings saved outside the project in .NET User Secrets.'
    } else {
        Write-Host 'Session settings applied. Start the backend from this same PowerShell window.'
    }
    Write-Host 'No SMS was sent. Configuration does not verify the Twilio credentials.'
} finally {
    if ($null -ne $settings) { $settings.Clear() }
    $json = $null
    $token = $null
    if ($null -ne $secureToken) { $secureToken.Dispose() }
}
