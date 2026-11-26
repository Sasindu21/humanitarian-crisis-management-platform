# HUMANAID troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `START-WEBSITE.cmd` says "Insufficient free memory" | Under 512 MB free RAM or 1 GB free virtual memory | Close memory-heavy apps. Check the page file is system-managed. See SQL Server memory below |
| Launcher says the database is not available | SQL Server service stopped, or `HumanitarianCrisisDB` missing | Start `MSSQLSERVER` or `MSSQL$SQLEXPRESS`; pass `-SqlServer .\SQLEXPRESS` for Express. The launcher never creates or replaces the database |
| Site unreachable (`ERR_CONNECTION_REFUSED`) | API process exited | Read the launcher console. A previous crash (`0xC00000FD`) happened during system-wide memory exhaustion (`RUNTIME-STABILITY.md`) |
| Startup error "The Production configuration is not safe to run" | `ASPNETCORE_ENVIRONMENT=Production` without production settings | Set the listed values (`DEPLOYMENT.md`). Never use `*` hosts or a blindly trusted SQL certificate on a public server |
| Startup error "JWT signing key …" | User secrets missing | Run the launcher once (it creates a local key), or set `Jwt__Key` (Base64, at least 32 bytes) |
| Startup error "Push is partially configured" | Only some `Push:*` values set | Run `scripts/New-VapidKeys.ps1 -Subject mailto:you@your-org` or remove all three |
| Console flooded with `Executed DbCommand` | EF logging category overridden with underscores | The key is `Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command` (dots kept). It defaults to `Warning` in `appsettings.json` |
| Sign-in returns 429 | Login rate limit (10 per 15 minutes per IP) | Wait for the `Retry-After` time |
| Correct password refused | Account locked after 5 failures (15 minutes) | Wait, or an administrator resets the password |
| Registration returns 429 | 5 per hour per IP | Wait. `New-DemoAccounts.ps1` reuses existing demo accounts |
| "Push notifications are not configured on this server" | No VAPID keys | `scripts/New-VapidKeys.ps1`, then restart |
| Push button says "Registration failed - permission denied" | Incognito window, notifications blocked, or headless browser | Use a normal window and allow notifications for the site; push needs HTTPS except on localhost |
| Email or SMS never arrive | Providers not configured (deliveries recorded as `Skipped/NotConfigured`) | Set SMTP or Twilio values (`DEPLOYMENT.md`); recipients must opt in on **My profile** |
| Evidence upload rejected (415 or 413) | Not JPEG, PNG, WebP or PDF by content, or over 5 MB | Convert or compress the file |
| "Road distance" shows a straight-line estimate | OSRM public server unreachable or rate limited | Expected fallback. Self-host OSRM and set `Routing__BaseUrl` for production |
| Address search unavailable (503) | Nominatim unreachable or rate limited | Enter the location manually |
| Analytics numbers lag by up to 30 s | Analytics cache (prevents SQL memory-grant stalls under load) | Set `Analytics__CacheSeconds` (0 disables) |
| Generated files under `backend/wwwroot` show as modified | Rebuilt bundle (new hashed file names) | Expected after the launcher rebuilds. Identical content no longer shows as changed (`.gitattributes` keeps LF) |
| Swagger missing | Only mapped in Development | Run in Development (the launcher does) and open `/swagger` |

## SQL Server memory on the 12 GB workstation

SQL Server's `max server memory` is 8,064 MB. With an IDE, a browser and the API also running, this
contributed to the earlier exhaustion. The setting is instance-wide, so a database administrator must decide
and apply it:

```sql
-- Review first:
SELECT name, value_in_use FROM sys.configurations WHERE name LIKE '%server memory%';
-- Suggested for this development workstation (all local databases share it):
EXEC sp_configure 'show advanced options', 1; RECONFIGURE;
EXEC sp_configure 'max server memory (MB)', 4096; RECONFIGURE;
```

Revert with the same command using the previous value (8064).
