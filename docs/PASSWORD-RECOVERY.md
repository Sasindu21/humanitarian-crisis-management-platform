# SMTP and password recovery

The backend uses the existing ASP.NET Core Identity account store. No database
migration is required. Passwords and reset tokens must never be placed in source,
Git, tickets, screenshots, or chat messages.

**SMTP delivery is intentionally disabled for final integration. Do not enter
email credentials or send real email until explicitly approved.** The website
launcher overrides SMTP and reset-link settings to empty values, even if User
Secrets or process-level credentials exist.

## Future SMTP configuration (pending approval)

1. Sign in to the Google account that HUMANAID will send email from. Enable
   [2-Step Verification](https://myaccount.google.com/signinoptions/two-step-verification).
2. Generate an app password named `HUMANAID SMTP` at
   [Google App Passwords](https://myaccount.google.com/apppasswords). Google may ask
   you to sign in again. Some managed or protected accounts do not offer app
   passwords; use the account administrator or another supported mail provider.
   Do not bypass Google account security. See
   [Google's app-password guidance](https://support.google.com/accounts/answer/185833).
3. Only after approval, in a private PowerShell window, from the repository root, run:

   ```powershell
   .\scripts\Configure-Smtp.ps1
   ```

   Enter the Gmail address and the generated 16-character app password at the
   prompts. The password prompt hides input. The script accepts the spaces in
   Google's grouped password and removes them. Do not use your normal Google
   password. The script reports configuration status only; it does not send mail
   or verify Google authentication.

   The integration launchers continue to disable email. Configuring credentials
   alone will not enable mail through `Start-Website.ps1` or `START-WEBSITE.cmd`.

The default settings last only for that PowerShell process. Start the backend in
the same window. Closing the window removes that process's environment settings.
The default reset-link origin is `http://localhost:5110`, matching
`Start-Website.ps1`. For the separate Vite development server, pass its origin:

```powershell
.\scripts\Configure-Smtp.ps1 -FrontendOrigin 'http://localhost:5173'
```

Use a fixed origin you control. Paths, credentials, query strings, and fragments
are rejected. HTTP is accepted only for loopback development; production requires
HTTPS. Reset links never use an incoming Host or forwarded header.

To keep development settings across windows, choose:

```powershell
.\scripts\Configure-Smtp.ps1 -Persist
```

This stores settings with the backend's existing .NET User Secrets identifier,
outside the repository, and also configures the current shell. The password is
sent to `dotnet user-secrets` through standard input, never command-line arguments
or a temporary file. Existing unrelated secrets remain intact. ASP.NET Core
loads User Secrets in `Development`, which `Start-Website.ps1` selects. User
Secrets are **not encrypted** and are for development only; see
[Microsoft's development-secret guidance](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0).
Do not share `dotnet user-secrets list` output.

## Server settings

For deployment, provide secrets through the host's secret manager or process
environment. Keep actual values out of checked-in configuration and frontend
environment files.

| Configuration key | Environment variable | Value |
| --- | --- | --- |
| `Email:Smtp:Host` | `Email__Smtp__Host` | `smtp.gmail.com` |
| `Email:Smtp:Port` | `Email__Smtp__Port` | `587` |
| `Email:Smtp:Username` | `Email__Smtp__Username` | Sender's full Gmail address |
| `Email:Smtp:Password` | `Email__Smtp__Password` | Privately generated app password |
| `Email:Smtp:Sender` | `Email__Smtp__Sender` | Same sender address |
| `PasswordReset:FrontendOrigin` | `PasswordReset__FrontendOrigin` | Public HTTPS frontend origin |

The sender requires complete configuration, uses STARTTLS and normal certificate
validation, and cancels asynchronous SMTP sends after 15 seconds. It cannot fall
back to sending credentials without TLS. Gmail's supported STARTTLS endpoint is
documented in [Google's SMTP settings](https://developers.google.com/workspace/gmail/imap/imap-smtp).

If `PasswordReset:FrontendOrigin` is absent, forgot-password still returns its
generic response and no request is queued; the server emits a fixed operational
warning. An invalid nonempty origin is rejected during startup. Delivery failures
are logged without the recipient, password, token, reset URL, or exception details.
Do not add request-body logging to recovery endpoints. HTTPS must protect the
frontend and API in production.

## Recovery behavior and verification

- `POST /api/auth/forgot-password` accepts `{ "email": "..." }`. Existing accounts,
  missing accounts, per-address limits, queue saturation, and delivery failures
  receive the same response: `If an account matches that email, a password reset
  link will be sent.` Delivery runs in a bounded background queue so response time
  does not disclose whether an account exists or whether SMTP is configured.
- `POST /api/auth/reset-password` accepts `{ "email": "...", "token": "...",
  "newPassword": "..." }`. New passwords use the existing Identity policy (at
  least 8 characters with upper/lowercase, number, and symbol), capped at 128
  characters. Invalid, expired, modified, reused, or wrong-account tokens return
  the same invalid-link response. Successful reset requires a new sign-in.
- Identity data-protection reset tokens expire after 30 minutes. Changing the
  password updates the security stamp, invalidating older reset tokens and
  existing bearer tokens. The API checks each bearer's security stamp against
  the account store. Existing sessions created before this update require a new
  sign-in because older tokens lack the stamp claim. A password reset does not
  bypass the existing 15-minute login lockout after repeated failed sign-ins.
- Links use `/reset-password#email=...&token=...`. The browser fragment keeps the
  token out of HTTP requests. The frontend removes it from the address bar when
  opened and retains it only in memory. Reloading after removal requires a new
  link. Reset tokens and passwords are never stored in browser storage; successful
  reset does not automatically sign in.
- Forgot-password permits 5 requests per IP per 15 minutes; reset permits 10.
  Recovery endpoints also share a global 100-request/minute limit. IP/global
  rejections return `429` with `Retry-After`. Per-address delivery permits at most
  1 per minute and 3 per hour, with the same generic forgot response. Cooldown
  keys are SHA-256 hashes, with at most 10,000 entries. Do not trust arbitrary
  forwarded IP headers; configure any production reverse proxy's trusted peers
  deliberately.

The current limiter, per-address cooldown, and 100-entry queue are in-process,
with one serialized email worker. Restarting loses queued requests and limiter
state. For multiple replicas or reliable delivery, provide a shared limiter and
durable queue before scaling. Share and protect the ASP.NET Core data-protection
key ring across replicas; losing keys invalidates outstanding reset links.

Run automated checks without SMTP credentials or real email delivery:

```powershell
dotnet test tests/HumanitarianCrisis.Api.Tests/HumanitarianCrisis.Api.Tests.csproj
powershell -NoProfile -File .\tests\Test-SmtpConfiguration.ps1
cd frontend
npm.cmd test
npm.cmd run lint
npm.cmd run build
```

After privately configuring a real sender, verify delivery manually with an
account you control: request a reset, open the email link, choose a new password,
confirm old-password sign-in fails and new-password sign-in succeeds, and confirm
reusing the link fails. An unknown account must show the same forgot response.
Automated tests use fake email delivery; a passing build does not verify Gmail
credentials. Google revokes app passwords after an account-password change; if
delivery stops, generate and privately configure a new app password.
