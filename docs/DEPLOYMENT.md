# HUMANAID deployment and rollback

This guide covers release preparation only. It does not authorize a public deployment or the purchase of services.

## Build an immutable release

From a clean review branch, run:

```powershell
$Output = 'D:\HUMANAID-Releases\release-20261125-01'
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Publish-Release.ps1 -Output $Output
```

The script runs `npm ci`, builds the React client, publishes the ASP.NET Core API in Release mode,
installs the client under the published `wwwroot`, generates an idempotent migration script, removes
development settings and writes `SHA256SUMS.txt`. It refuses to overwrite a non-empty directory.

## Required production configuration

Store values in the platform secret store or protected environment, never in source control.

| Setting | Requirement |
|---|---|
| `ConnectionStrings__DefaultConnection` | SQL Server connection with `Encrypt=True`; use a trusted certificate and avoid `TrustServerCertificate=True` on public networks |
| `Jwt__Key` | Random secret of at least 32 bytes; shared consistently by all instances |
| `Jwt__Issuer`, `Jwt__Audience` | Stable deployment-specific identifiers |
| `AllowedHosts` | Exact public host names, never `*` |
| `Cors__AllowedOrigins__0` | Exact HTTPS frontend origin only when frontend and API are cross-origin |
| `PasswordReset__FrontendOrigin` | Exact public HTTPS origin |
| `DataProtection__KeysPath` | Persistent access-restricted directory shared by instances that must accept each other's reset tokens |
| `ForwardedHeaders__KnownProxies__0` | Exact reverse-proxy IP when a proxy terminates TLS |
| `Email__Smtp__*` | Optional approved SMTP provider; password in secret store |
| `Sms__Provider`, `Sms__Twilio__*` | Optional Twilio configuration; trial restrictions apply |
| `Push__Subject`, `Push__PublicKey`, `Push__PrivateKey` | Optional VAPID contact and P-256 key pair; private key is secret |
| `Routing__BaseUrl` | OSRM-compatible routing server; the public demo server allows light use only, so self-host OSRM for production |
| `Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command` | `Warning` (the default in `appsettings.json`); the dots are part of the category name, so never replace them with underscores |
| `Operations__MigrateOnStartup` | `false` for shared/production environments |
| `Operations__GrantAdminEmail` | Must be absent in Production |

Production startup fails closed when required host, reset-origin, data-protection or SQL transport
settings are unsafe. Serve the application through HTTPS; browsers require a secure context for Push.

## Database deployment

1. Take and verify a full SQL Server backup with checksums.
2. Review `database/migrate-idempotent.sql` and the EF migrations against a restored staging copy.
3. Apply the reviewed script using a database deployment identity during a maintenance window.
4. Keep the runtime identity on least privilege; do not grant schema-change privileges permanently.
5. Verify `__EFMigrationsHistory`, `/health/ready`, key table counts and a read-only login workflow.

Never use the schema reference SQL file to upgrade an existing database. EF migrations are authoritative.

## Hosting checks

- Terminate TLS with a current certificate and redirect HTTP to HTTPS.
- Persist Data Protection keys and release files outside ephemeral container storage.
- Restrict SQL Server network access to application hosts.
- Configure centralized logs without request bodies, tokens or contact details.
- Use a shared gateway/distributed limiter for multiple API instances.
- Check `/health/live` for process liveness and `/health/ready` for database readiness.
- Confirm `sw.js` is served from the site root with `Cache-Control: no-cache`.
- Confirm CSP, HSTS and other security headers in the real HTTPS environment.

## Rollback

Keep the previous release directory and the pre-deployment full backup. If application verification
fails, stop traffic, redeploy the previous immutable release and restore the database only when the
reviewed migration is not backward-compatible. A database restore discards post-backup writes and
therefore requires explicit operational approval. Prefer a reviewed forward-fix for additive migrations.

Record release commit, manifest hash, migration IDs, backup location, verification results and approver.

## Production start-up checks

In `Production` the API refuses to start until all of these are fixed (`ProductionReadiness`):

- `AllowedHosts` is `*`.
- `PasswordReset:FrontendOrigin` is missing.
- `DataProtection:KeysPath` is missing.
- `Operations:GrantAdminEmail` is set.
- The SQL connection is unencrypted or trusts any server certificate.
- Push is configured with an example contact address.

Each problem is listed in the start-up error, without any secret values.

## Container deployment (single host)

`Dockerfile` builds the React client and the API into one non-root image (`ASPNETCORE_ENVIRONMENT=Production`,
port 8080, Data Protection keys in a volume). `deploy/docker-compose.yml` runs three services:

- **Caddy:** automatic Let's Encrypt HTTPS on ports 80 and 443; the only service with published ports.
- **API:** on a private network behind the proxy.
- **SQL Server 2022:** private network only, memory capped with `MSSQL_MEMORY_LIMIT_MB`.

```bash
cd deploy
cp .env.example .env          # fill in every value; never commit .env
docker compose up -d --build  # first start: MIGRATE_ON_STARTUP=true, then set it back to false
```

Status on 26 November 2026, rechecked in the final pass:

- `docker compose config` validates.
- The Docker CLI is installed (Docker Desktop), but the engine was not running: `npipe:////./pipe/dockerDesktopLinuxEngine` was not found.
- So the image was **not built or run**. Starting the engine was not attempted, because it reserves several GB of memory on a workstation that has already had a memory-exhaustion incident.
- To build it: start Docker Desktop, run `docker build -t humanaid:local .` from the repository root, then follow the `deploy` steps above.
- Do a trial build on the target host before going live.

Point probes at `GET /health/live` (process) and `GET /health/ready` (database). For a host without
containers, use `scripts/Publish-Release.ps1` and the checks above.

## Hosting options (React + ASP.NET Core + SQL Server)

Prices and free-tier limits change; confirm them before choosing. No paid resource has been created.

| Option | Fits | Notes |
|---|---|---|
| Small Linux VPS (about 4 GB RAM) with `deploy/docker-compose.yml` | Whole stack on one machine; cheapest predictable cost | SQL Server on Linux needs at least 2 GB RAM; you patch and back up the server |
| Azure App Service (Linux, B1 or free F1 for trials) + Azure SQL Database (free serverless offer or Basic) | Managed HTTPS, managed backups | Set the environment variables as App Settings and the secrets in Key Vault; Azure for Students credit may apply |
| Free ASP.NET + MS SQL shared hosts | Coursework demonstrations only | Limited resources and custom-domain HTTPS; not for real personal data |

### Separate frontend and backend hosting (for example Vercel + Railway)

Contributed by IsumDilhara and adapted for SQL Server. The single-origin options above remain the default.

- **Frontend:** deploy `frontend/` as a static Vite site. `frontend/vercel.json` rewrites every path to
  `index.html` so `/reset-password` and other client routes load. Set `VITE_API_BASE_URL` to the backend's
  public HTTPS origin at build time (see `frontend/.env.example`); `frontend/src/apiUrl.js` prefixes `/api/...`
  requests with it. Leave it empty for local and single-origin hosting.
- **Backend:** use the `Dockerfile` and the variables in `railway.env.example`. `Cors__AllowedOrigins__0` and
  `PasswordReset__FrontendOrigin` must be the exact frontend HTTPS origin. Mount a persistent volume for
  `DataProtection__KeysPath`.
- **Database:** SQL Server only. The PostgreSQL migration in the source repository was not adopted.
- **Map tiles:** the map uses Humanitarian OpenStreetMap tiles from `*.tile.openstreetmap.fr`; the backend
  Content-Security-Policy allows that host (checked by `frontend/test/mapTileCsp.test.js`).
- **Not verified:** no hosted Vercel or Railway deployment was created or tested during this work.

A public deployment that holds real personal data also needs a privacy notice, a data-retention decision,
monitoring and alerting, and a penetration test. None of these exist yet.

## Backup and recovery

- **Before every schema change:** take a copy-only, checksummed backup and verify it.

  ```sql
  BACKUP DATABASE [HumanitarianCrisisDB] TO DISK = N'D:\HUMANAID-Backups\SQL\HumanitarianCrisisDB-<reason>-<yyyymmdd>.bak' WITH CHECKSUM, COPY_ONLY, INIT;
  RESTORE VERIFYONLY FROM DISK = N'...bak' WITH CHECKSUM;
  ```

- **Restore to a new name and inspect it first.** Never restore over the live database without a fresh backup:

  ```sql
  RESTORE DATABASE [HumanitarianCrisisDB_Restore] FROM DISK = N'...bak'
    WITH MOVE 'HumanitarianCrisisDB' TO N'...\HumanitarianCrisisDB_Restore.mdf',
         MOVE 'HumanitarianCrisisDB_log' TO N'...\HumanitarianCrisisDB_Restore_log.ldf', CHECKSUM;
  ```

  Use `RESTORE FILELISTONLY` to read the logical file names first.
- **Production:** run scheduled full backups plus transaction-log backups (FULL recovery). Keep copies off the host. Test a restore every month.
- **Data Protection keys and VAPID keys are part of the backup set.** Losing the keys invalidates password-reset links; losing the VAPID keys means every device must turn push on again.

## Provider configuration (needs your credentials)

All of these come from user secrets (development) or environment variables (production), never Git.

Development (from the repository root):

```powershell
dotnet user-secrets set "Email:Smtp:Host" "smtp.your-provider.example" --project backend
dotnet user-secrets set "Email:Smtp:Port" "587" --project backend
dotnet user-secrets set "Email:Smtp:Username" "<username>" --project backend
dotnet user-secrets set "Email:Smtp:Password" "<app password>" --project backend
dotnet user-secrets set "Email:Smtp:Sender" "HUMANAID <no-reply@your-domain>" --project backend
powershell -File scripts\New-VapidKeys.ps1 -Subject mailto:operations@your-domain
```

Readiness check (26 November 2026):

- User secrets hold only the JWT and VAPID (Web Push) settings. No SMTP or Twilio values are configured, so live email and SMS have **not** been verified.
- Both channels show *Not configured* under **User roles → Communications**, and deliveries are recorded as skipped.

Secure setup without typing secrets on the command line (secrets go through hidden prompts and stdin, never arguments, files or history):

```powershell
# Gmail SMTP: needs a Google app password
powershell -ExecutionPolicy Bypass -File scripts\Configure-Smtp.ps1 -Persist
# Twilio SMS: Account SID, E.164 sender number, Auth Token (hidden)
powershell -ExecutionPolicy Bypass -File scripts\Configure-Twilio.ps1 -Persist
# The local launcher disables SMTP and SMS unless messaging is explicitly enabled
powershell -ExecutionPolicy Bypass -File scripts\Start-Website.ps1 -EnableMessaging
```

To verify live delivery:

1. Sign in with an account you own.
2. Opt in to email or SMS on **My profile**.
3. Trigger a case notice for that account (for example, approve one of its requests).
4. Check **User roles → Communications** for a *Sent* delivery, then confirm the message arrived.

Twilio trial accounts can only text verified numbers.

Notes:

- **Command history.** Typed values end up in shell history. Prefer pasting them from a password manager, then clearing the history.
- **Launcher overrides.** By default, `scripts/Start-Website.ps1` blanks the SMTP settings and sets `Sms:Provider` to `Disabled`, so a local run never sends email or SMS by accident, even when Twilio settings are saved in User Secrets. Pass `-EnableMessaging` to keep them.
- **Restart and check.** Restart, open **User roles → Communications** as Admin, and confirm each channel shows *configured*. Then trigger a notice for a test account that opted in, using a phone or mailbox you own. Twilio trial accounts can only text verified numbers.
