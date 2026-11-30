# HUMANAID security

Each control is listed with where it is implemented and how it is verified. Automated evidence:

- `tests/HumanitarianCrisis.Api.Tests` (xUnit).
- `tests/e2e` (SQL Server, Chrome and axe).

## Authentication and sessions

| Control | Implementation | Verification |
|---|---|---|
| Password hashing | ASP.NET Core Identity (PBKDF2 with per-user salt); minimum 8 characters with upper, lower, digit and symbol | Identity defaults; registration tests |
| Account lockout | 5 failed sign-ins → 15-minute lockout; the correct password is refused while locked, with the same generic message | `ProductionReadinessTests.Five_wrong_passwords_lock_the_account_without_revealing_it` |
| JWT | HMAC-SHA256 with a key of at least 32 bytes from user secrets or environment; issuer, audience and lifetime validated; 60-minute expiry; zero clock skew | Startup refuses a missing or short key; tampered-token E2E check returns 401 |
| Session revocation | `security_stamp` claim checked on **every** request; role revocation, password reset or lockout ends existing tokens | `RolePermissionMatrixTests`; E2E "revoking a role ends the existing session immediately" |
| Password reset | Identity tokens valid 30 minutes; delivered only by email; links carry the token in the URL fragment (not sent to servers or logs); answers never reveal whether an account exists; rate limited | `PasswordRecoveryTests`, `PasswordResetSafeguardsTests` |
| Client token storage | `sessionStorage` (cleared when the tab closes); sign-out also unsubscribes push | Frontend tests, browser E2E |

## Authorisation

- **Ten roles** map to the nine SE205.3 actors plus registered volunteers. Rules are enforced with `[Authorize(Roles = OperationsAccess.*)]` **and** in business logic: citizens only ever see their own requests, evidence and timelines; staff identities are hidden from requesters; approvals for money are Admin-only.
- **Admin cannot be granted through the API**, and public registration always creates a `Viewer`.
- **Development-only administrator bootstrap.** `Operations:GrantAdminEmail` works only in Development. In Production its presence stops start-up (`ProductionReadiness`).
- **Verification:**
  - the 10-role matrix in xUnit and live on SQL Server;
  - browser menus per role;
  - anonymous 401 on every protected area;
  - forbidden cross-user reads return 403 or 404.

## Input and data protection

| Threat | Control |
|---|---|
| SQL injection | EF Core parameterised queries only; no raw SQL built from input. E2E sends injection text to search |
| XSS | React escapes output; no `dangerouslySetInnerHTML` on user data. CSP in Production: `default-src 'self'; script-src 'self'; object-src 'none'; frame-ancestors 'none'` |
| CSRF | The API authenticates with a bearer header, not cookies, so browsers cannot forge authenticated requests; CORS allows only configured HTTPS origins |
| Unsafe uploads | Evidence must be JPEG, PNG, WebP or PDF, identified by **magic bytes** (a script renamed `.png` is rejected with 415); at most 5 MB (request size limit), 5 per request, 20 uploads per hour per user; names sanitised; stored in the database, never under the web root; downloaded only as attachments with `Content-Security-Policy: sandbox` and `nosniff` |
| SSRF (push endpoints) | Push subscription URLs must be HTTPS on known push-service hosts (FCM, Mozilla, Apple, WNS); re-checked before every send |
| Host-header attacks | `AllowedHosts` must list real host names in Production (start-up check); verified 400 for a foreign Host |
| Sensitive data | Delivery ledger stores no message text or contact details; CSV exports contain no emails; errors return problem details without stack traces; logs record actor IDs, not secrets |
| Request flooding | Rate limits: login 10 per 15 minutes per IP; registration 5 per hour; password recovery 5–10 per 15 minutes; geocoding and routing 20 per minute; push subscription 20 per hour; push test 3 per 10 minutes; evidence 20 per hour; assistant 30 per 10 minutes. 429 includes `Retry-After` |

## Transport and headers

- Production: HTTPS redirection and HSTS. Behind a proxy, `ForwardedHeaders:KnownProxies` must name the proxy.
- All environments: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy`, `X-Permitted-Cross-Domain-Policies: none`.
- `/sw.js` is served with `Cache-Control: no-cache`, so service-worker fixes reach clients immediately.

## Secrets

- **Never in Git.** JWT key, SQL credentials, SMTP and Twilio credentials and the VAPID private key come from .NET user secrets (development) or environment variables or a secret store (production).
- **Ignored files.** `.gitignore` excludes `appsettings.*.json` (except the empty Development file), `.env` and `deploy/.env`.
- **Scan on 26 November 2026.** The scan covered the 267 Git-bound text files. It found only synthetic test passwords for in-memory test databases and CI passwords generated per run. No real keys, tokens or personal email addresses.
- **Demo accounts** (`scripts/New-DemoAccounts.ps1`): only on a local Development site; random passwords written to `%LOCALAPPDATA%\HUMANAID\demo-accounts.txt`, readable only by the current Windows user.

## Isolated end-to-end test mode

`backend/E2eTestSupport.cs` (adapted from IsumDilhara's repository) is active only when **both**
`ASPNETCORE_ENVIRONMENT=E2E` and `Testing:E2E=true` are set; either one alone stops startup. In that mode:

- The connection string must name a local SQL Server (`localhost`, `.`, `(local)` or `127.0.0.1`, optionally
  with an instance name) and a disposable `HUMANAID_E2E_[FINAL_]<yyyymmdd>_<nn>` database. `HumanitarianCrisisDB`
  and other names are refused at startup (`E2eTestSafetyTests`).
- Email, SMS and Web Push senders are replaced by a sender that posts to an HTTP loopback `/capture`
  endpoint, and every `HttpClient` request to a non-loopback host is rejected before it is sent.
- HTTPS redirection and HSTS are skipped because the harness uses plain HTTP on loopback. Production and
  Development behaviour is unchanged.

The source repository's other startup changes were **not** adopted: trusting every forwarding proxy
(`KnownNetworks.Clear()`), which would let clients spoof their IP and bypass rate limits, and catching role-seeding
failures at startup, which would let the app run without its roles.

## Production fail-fast (`ProductionReadiness`)

The API will not start in Production if any of these is true:

- `AllowedHosts` is `*`.
- `PasswordReset:FrontendOrigin` or `DataProtection:KeysPath` is missing.
- The development administrator bootstrap (`Operations:GrantAdminEmail`) is set.
- SQL Server encryption is off.
- The SQL server certificate is trusted blindly without the explicit private-network override.
- The push contact address is an example address.

## Dependencies

`dotnet list package --vulnerable --include-transitive` (API and tests) and `npm audit` reported no known
vulnerabilities on 26 November 2026. The only new dependencies:

- `Lib.Net.Http.WebPush` (MIT), which uses .NET's built-in cryptography.
- `axe-core`, a development-only dependency used by the accessibility tests.

## Known gaps

- No external penetration test.
- No formal WCAG audit.
- TLS is configured on the host or proxy (see `deploy/`), not inside the app.
- Behind a platform proxy with changing addresses (for example Railway), the app sees the proxy IP, so the
  per-IP login and registration limits are shared by all clients until fixed proxy addresses can be listed in
  `ForwardedHeaders:KnownProxies`.
- Production log retention and alerting are the host's responsibility.
