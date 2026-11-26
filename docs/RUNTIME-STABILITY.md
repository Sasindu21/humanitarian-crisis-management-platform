# Runtime stability incident: 25 November 2026

## Observed symptom

The API exited with Windows status `0xC00000FD` (`-1073741571`) and clients then received
`ERR_CONNECTION_REFUSED`. The last application log was an EF Core outbox query failure, but temporal
order alone does not make that query the cause.

## Root-cause evidence

Windows recorded two low-virtual-memory popups at 21:04:19 and 21:04:58. SQL Server emitted error 701
(`insufficient system memory`) from 21:04:21, Kestrel reported thread-pool starvation, and the EF query
failed only after waiting about 25 seconds for SQL Server. In the same failure window, unrelated Windows
components failed: Diagnostic Tracking crashed, NVIDIA `nvcontainer.exe` also exited with
`0xC00000FD`, Desktop Window Manager restarted, and ESENT rejected writes because the operating system
returned out-of-memory errors. The API and NVIDIA process crashed at the same second in different native
offsets. This is system-wide virtual-memory exhaustion, not evidence of recursive application code.

The outbox implementation is iterative: one hosted loop creates one scoped processor, loads a bounded
batch, iterates subscribers and awaits a bounded delay/signal between cycles. Database exceptions are
caught at the hosted-service boundary. The affected database currently has no outbox rows. Automated
tests cover retry, duplicate prevention, failed-channel isolation and Web Push delivery.

## Corrective controls

- Keep the Windows page file system-managed or explicitly sized for peak development workloads.
- Avoid running memory-heavy IDE, browser, container and AI workloads concurrently on a 12 GB host.
- Configure a conservative SQL Server maximum-memory limit appropriate to the machine after considering
  other databases; this is an administrator decision, not an application migration.
- Monitor Windows committed memory, page-file usage, SQL error 701 and Kestrel heartbeat starvation.
- Run production hosting on a supported, capacity-planned server rather than a development workstation.
- The dispatcher retains bounded batches, back-off, cancellation and exception isolation; do not replace
  these with recursive retry or unbounded in-memory queues.

The local launcher now reads Windows free physical/virtual memory before dependency installation or
application startup. It refuses to start below 512 MB free physical memory or 1 GB free virtual memory,
and lowers routine EF database-command logging to `Warning` so the two-second outbox safety poll does
not flood the console or Windows event log. Production monitoring and capacity planning remain required.

`ERR_CONNECTION_REFUSED` was a consequence of the process exit, not a separate networking defect.

## Verification on 25 November 2026 (after the incident)

**Logging fix.** The EF Core command category is `Microsoft.EntityFrameworkCore.Database.Command`. In
environment variables the colons become `__` but the dots stay
(`Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Warning`); replacing the dots with
underscores silently left Information logging on. The level is now also set in `appsettings.json`, so
every way of starting the API is covered. `ProductionReadinessTests` asserts the category is below
Information in the real host, and the SQL Server end-to-end run counted **0** EF command Information lines.

**Sustained load (isolated database `HUMANAID_E2E_20261125_07`, published Release build, 8 concurrent
clients, mixed reads and writes including AI triage decisions and outbox notifications, 12 minutes).**

| Measure | Result |
|---|---|
| Requests | 112,701 (4,511 writes) |
| Responses | 108,190 × 200, 4,511 × 201; no 4xx/5xx, no network errors |
| Server log | 0 `fail`/`crit` lines; process alive throughout |
| Latency | p50 17 ms, p95 124 ms, p99 242 ms |
| API private memory | 125 MB (first third) → 145 MB (last third), peak 165 MB: plateau, no leak trend |
| Handles / threads | 677 → 830 (peak 850) / 28 → 35 (peak 42) |
| System free virtual memory | never below 13.4 GB |

One request measured 101 s on the client. The server log showed no slow query, error or warning at
that time. The load generator's memory sampler then called PowerShell synchronously, which freezes the
Node event loop and inflates client-side timings; the sampler is now asynchronous and records any request
slower than 5 s (see the rerun below).

**Workstation recommendation (not changed by this work).** SQL Server's `max server memory` is
8,064 MB on this 12 GB machine. That lets SQL Server take most of RAM next to the IDE, browser and API, which
matches the SQL error 701 seen during the incident. A database administrator should consider about 3,072–4,096 MB
for development here: `EXEC sp_configure 'max server memory (MB)', 4096; RECONFIGURE;`. This is a server-wide
setting, so it was documented rather than applied.

### Reruns on the final build

| Run | Requests (writes) | Errors | p50 / p95 / p99 | Private memory (first → last third, peak) | Notes |
|---|---|---|---|---|---|
| 10 min, `HUMANAID_E2E_20261125_08` | 53,672 (2,149) | 0 | 14 / 86 / 213 ms | 108 → 122 MB, 150 | Synchronised 5–8 s stalls every 20 s matched the sampler's WMI query |
| 5 min with slow-request paths | 21,494 (862) | 0 | 26 / 163 / 307 ms | 100 → 140 MB, 171 | **Real defect:** `GET /api/operations-analytics` took 25–50 s under load |
| 10 min, final build, `HUMANAID_E2E_20261126_01` | 133,820 (5,356) | 0 | 16 / 117 / 179 ms | 126 → 182 MB, 203 | Analytics fixed; worst 10.5 s across six endpoints at once (machine-wide pause) |

**Analytics defect.** A probe sampled `sys.dm_exec_requests` during concurrent analytics reads and writes.
The long waits were `RESOURCE_SEMAPHORE`: SQL Server queueing memory grants for the dashboard's roughly 30
GROUP BY and sort queries. There was no lock blocking. Idle calls take 60 ms, and 8 parallel calls take
130–260 ms. `CachedOperationsAnalyticsService` (Decorator) now reuses each filter set's result for
`Analytics:CacheSeconds` (default 30), and concurrent misses wait for the first computation. Covered by
`AnalyticsCacheTests`.

**Scalability note.** List endpoints such as `GET /api/emergency-requests` and the requests CSV return every
row. As the load test added about 5,000 requests, response sizes and API memory grew with them; this is not
a leak. Production use should add paging and filtering before data volumes grow.

### Paging (before/after, 26 November 2026)

Measured on `HUMANAID_E2E_20261126_01`, which holds 5,360 requests after the load test (15 calls each, median and p90):

| Endpoint | Median | p90 | Response |
|---|---|---|---|
| `GET /api/emergency-requests` (unpaged, before) | 97 ms | 118 ms | 2,230 kB |
| `GET /api/emergency-requests/search?pageSize=25` (paged, after) | 9 ms | 10 ms | 10 kB |
| `…/search?type=Water&sort=priority` | 24 ms | 26 ms | 10 kB |

The staff requests screen now uses the paged endpoint, with server-side status, type, text and priority
filters and sorting. The unpaged endpoint is kept for existing consumers.
The frontend's initial JavaScript fell from 694 kB to 281 kB (85 kB gzip) after lazy-loading every page except
the dashboard.
