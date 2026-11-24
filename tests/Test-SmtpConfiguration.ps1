# Tests only synthetic inputs. No Google connection or User Secrets write occurs.
$ErrorActionPreference = 'Stop'
$configurationScript = Join-Path (Split-Path $PSScriptRoot -Parent) 'scripts/Configure-Smtp.ps1'
$keys = @('Email__Smtp__Host', 'Email__Smtp__Port', 'Email__Smtp__Username',
    'Email__Smtp__Password', 'Email__Smtp__Sender', 'PasswordReset__FrontendOrigin')
$original = @{}
foreach ($key in $keys) { $original[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }

function Assert-True([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw "SMTP configuration test failed: $Message" }
}
function Read-Host {
    param([string]$Prompt, [switch]$AsSecureString)
    if ($AsSecureString) {
        $global:humanaidSmtpTest_hiddenPromptUsed = $true
        return ConvertTo-SecureString $global:humanaidSmtpTest_fakePassword -AsPlainText -Force
    }
    return $global:humanaidSmtpTest_fakeEmail
}
function dotnet {
    $global:humanaidSmtpTest_dotnetCalls++
    $global:humanaidSmtpTest_dotnetArguments = @($args)
    $global:humanaidSmtpTest_dotnetInput = ($input | Out-String)
    $global:LASTEXITCODE = 0
}
function Assert-Rejected([string]$Origin = 'http://localhost:5110') {
    $before = [Environment]::GetEnvironmentVariable('Email__Smtp__Password', 'Process')
    $rejected = $false
    try { & $configurationScript -FrontendOrigin $Origin *> $null }
    catch { $rejected = $true }
    Assert-True $rejected 'invalid configuration must be rejected'
    Assert-True ([Environment]::GetEnvironmentVariable('Email__Smtp__Password', 'Process') -eq $before) 'a failed setup must preserve existing settings'
}

try {
    $parseErrors = $null
    $tokens = $null
    $null = [System.Management.Automation.Language.Parser]::ParseFile(
        $configurationScript, [ref]$tokens, [ref]$parseErrors)
    Assert-True ($parseErrors.Count -eq 0) 'script must parse'

    $global:humanaidSmtpTest_fakeEmail = 'smtp-test@gmail.com'
    $global:humanaidSmtpTest_fakePassword = (('a' * 4), ('b' * 4), ('c' * 4), ('d' * 4)) -join ' '
    $global:humanaidSmtpTest_hiddenPromptUsed = $false
    $global:humanaidSmtpTest_dotnetCalls = 0
    $global:humanaidSmtpTest_dotnetInput = $null
    $output = & $configurationScript 6>&1 | Out-String
    Assert-True $global:humanaidSmtpTest_hiddenPromptUsed 'password prompt must use SecureString'
    Assert-True ($global:humanaidSmtpTest_dotnetCalls -eq 0) 'default setup must not persist settings'
    Assert-True ($env:Email__Smtp__Host -eq 'smtp.gmail.com') 'SMTP host'
    Assert-True ($env:Email__Smtp__Port -eq '587') 'STARTTLS port'
    Assert-True ($env:Email__Smtp__Username -eq $global:humanaidSmtpTest_fakeEmail) 'SMTP username'
    Assert-True ($env:Email__Smtp__Sender -eq $global:humanaidSmtpTest_fakeEmail) 'SMTP sender'
    Assert-True ($env:Email__Smtp__Password -eq ($global:humanaidSmtpTest_fakePassword -replace '\s', '')) 'grouped password normalization'
    Assert-True ($env:PasswordReset__FrontendOrigin -eq 'http://localhost:5110') 'development origin'
    Assert-True (!$output.Contains(($global:humanaidSmtpTest_fakePassword -replace '\s', ''))) 'output must not expose the password'
    Assert-True (!$output.Contains($global:humanaidSmtpTest_fakeEmail)) 'output should report sender status only'

    & $configurationScript -Persist -FrontendOrigin 'https://humanaid.example' *> $null
    Assert-True ($global:humanaidSmtpTest_dotnetCalls -eq 1) 'persist setup must invoke User Secrets once'
    Assert-True (($global:humanaidSmtpTest_dotnetArguments -join ' ') -notmatch ($global:humanaidSmtpTest_fakePassword -replace '\s', '')) 'password must not be a process argument'
    Assert-True ($global:humanaidSmtpTest_dotnetArguments[0] -eq 'user-secrets' -and $global:humanaidSmtpTest_dotnetArguments[1] -eq 'set') 'persist command'
    $saved = $global:humanaidSmtpTest_dotnetInput | ConvertFrom-Json
    Assert-True ($saved.'Email:Smtp:Password' -eq ($global:humanaidSmtpTest_fakePassword -replace '\s', '')) 'password must be provided through stdin'
    Assert-True ($saved.'PasswordReset:FrontendOrigin' -eq 'https://humanaid.example') 'persist configured origin'

    Assert-Rejected 'http://humanaid.example'
    Assert-Rejected 'https://humanaid.example/reset-password'
    Assert-Rejected 'https://name@humanaid.example'
    Assert-Rejected 'https://humanaid.example?token=invalid'
    Assert-Rejected 'https://humanaid.example#invalid'
    Assert-Rejected 'file:///C:/test'
    $global:humanaidSmtpTest_fakeEmail = 'Sender <smtp-test@gmail.com>'
    Assert-Rejected
    $global:humanaidSmtpTest_fakeEmail = 'smtp-test@example.com'
    Assert-Rejected
    $global:humanaidSmtpTest_fakeEmail = 'smtp-test@gmail.com'
    $global:humanaidSmtpTest_fakePassword = 'short'
    Assert-Rejected
    $global:humanaidSmtpTest_fakePassword = ('!' * 16)
    Assert-Rejected
    Assert-True ($global:humanaidSmtpTest_dotnetCalls -eq 1) 'invalid input must never persist'
    Write-Host 'SMTP configuration tests passed (synthetic inputs; no network or secret-store writes).'
} finally {
    foreach ($key in $keys) {
        [Environment]::SetEnvironmentVariable($key, $original[$key], 'Process')
    }
    $global:humanaidSmtpTest_fakePassword = $null
    $global:humanaidSmtpTest_dotnetInput = $null
    Remove-Item Function:\Read-Host -ErrorAction SilentlyContinue
    Remove-Item Function:\dotnet -ErrorAction SilentlyContinue
}
