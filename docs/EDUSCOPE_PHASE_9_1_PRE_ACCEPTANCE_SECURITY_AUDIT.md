# EduScope — TSK-901 Pre-Acceptance Security Audit Report

## 1. Audited Branch and Exact Commit SHA
- **Branch**: `feature/phase-9-1-security-hardening`
- **HEAD Commit SHA**: `81d46354e1147d150d7df6503db807892ba2f97f`
- **Accepted `main` Baseline**: `2a611374e4f13c3ebec77d604b19da68be29dce5`
- **Audit Date**: 2026-12-16
- **Scope**: Read-only pre-acceptance security audit (zero production code modified).

---

## 2. Git and Migration Integrity Findings (A0)
- **Diff against `main`**: `35 files changed, 5239 insertions(+), 159 deletions(-)`. All intended modifications are committed on `feature/phase-9-1-security-hardening`; `main` remains untouched at `2a611374e4f13c3ebec77d604b19da68be29dce5`.
- **Migration & Snapshot**: `20261215183514_Phase91SecurityHardening.cs`, `.Designer.cs`, and `EduScopeDbContextModelSnapshot.cs` add 3 additive columns to `FileAttachments` (`MalwareScanStatus` default `0`, `MalwareScannerName`, `ScannedAtUtc`).
- **Idempotent SQL Script**: `docs/migrations/20261215_Phase91SecurityHardening_Idempotent.sql` matches the migration.
- **Protected DBs**: Migration has **not** been applied to `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, or `EduScope_ManualQA_PrintDebt`.
- **Completion Report Section 18 Placeholder**: `EDUSCOPE_PHASE_9_1_SECURITY_HARDENING_COMPLETION_REPORT.md` was written and committed *in* `81d46354e1147d150d7df6503db807892ba2f97f`, so the SHA was not yet known before `git commit` ran. Reconciled here: the exact commit SHA is `81d46354e1147d150d7df6503db807892ba2f97f`.

---

## 3. A1–A12 PASS / FAIL / NOT VERIFIED Matrix

| Area | Status | Summary |
| :--- | :---: | :--- |
| **A0** Git, migration & evidence integrity | **PASS** | Branch, diff, migration, idempotent SQL, and protected DBs verified; Section 18 SHA reconciled. |
| **A1** IDOR & privileged authorization | **PASS** | `OrganizationsController`/`TenantService`, `CoordinatorScopeService`, `DashboardService`, `CorrectiveActionService`, `AssessmentExecutionService`, `TeacherFormService` enforce tenant/role/support-session boundaries. |
| **A2** SQL Server quota concurrency | **FAIL** | `sp_getapplock` return code is not checked (`ExecuteSqlRawAsync` discards `RETURN` code `< 0` on timeout/deadlock). |
| **A3** Malware scanning & quarantine | **PARTIAL / NOT VERIFIED** | Fail-closed upload gate & quarantine download block implemented; live ClamAV (`clamd`) **NOT VERIFIED** (no daemon installed); `GetAuthorizedFileAsync` does not block `Pending`/`UnscannedDevOnly` when `RequireMalwareScan = true`. |
| **A4** Authentication, rate limiting & demo login | **FAIL (BLOCKING)** | Lockout, non-enumeration, and `429` rate limiting work; however, `EnableDemoQuickLogin` is NOT blocked in `IsProduction()` (`AuthController.cs:88`, `_Layout.cshtml:26`), and `60/min` per-IP rate limit is per-process. |
| **A5** CSRF & browser mutation protection | **PASS** | `[ValidateAntiForgeryToken]` enforced on `TasksController`, `TemplatesController.PreviewCalculate`, and `POST`-only `/auth/logout`; `GET /auth/logout` returns `405`. |
| **A6** XSS, CSP, CORS & security headers | **PASS** | `Tasks/Details.cshtml` and `Students/Index.cshtml` escaped; CSP, `X-Frame-Options: DENY`, `nosniff`, `Referrer-Policy`, and restricted CORS applied (`'unsafe-inline'` noted as pragmatic compatibility trade-off). |
| **A7** Configuration & deployment security | **PASS** | Production `JwtSettings:Secret` fails closed; `CookieSecurePolicy.Always` in non-Dev/Test; `HealthController` hides environment outside Development. |
| **A8** Audit integrity & regression | **PASS** | Phase 8.4 `AuditLog` append-only EF/SQL trigger and `SupportSession` guarantees preserved. |
| **A9** NuGet & static-security scan | **NOT VERIFIED** | `dotnet list package --vulnerable` timed out on external NuGet feed; zero new packages added since `2a61137`. |
| **A10** Full functional regression | **PASS** | `206/206` Unit tests + `343/343` SQL Server Integration tests passing. |
| **A11** Protected DB & file safety | **PASS** | All 4 protected DBs `ONLINE` and untouched (`EduScopeDb_New` at `20261206170811_Phase63CorrectiveActionsTracker`). |
| **A12** Documentation & backlog consistency | **PASS** | `TSK-901` is `In Review`; `main` untouched; `EVIDENCE-DEBT-01..04` and `EVIDENCE-QA-01` status reviewed. |

---

## 4. Confirmed Vulnerabilities, Severity, Root Cause & Exact Source Location

1. **BLOCKING (High/Critical) — Production Demo-Login Configuration Bypass**:
   - **Location**: `src/EduScope.Web/Controllers/AuthController.cs:88`, `src/EduScope.Web/Views/Shared/_Layout.cshtml:26`
   - **Root Cause**: `var isDemoEnabled = _environment.IsDevelopment() || _configuration.GetValue<bool>("EnableDemoQuickLogin");` allows `/auth/switch-demo` in Production if `EnableDemoQuickLogin` is accidentally set to `true`.
2. **HIGH — Unchecked `sp_getapplock` Return Code**:
   - **Location**: `src/EduScope.Infrastructure/Services/FileStorageService.cs:164`
   - **Root Cause**: `ExecuteSqlRawAsync("EXEC sp_getapplock ...")` ignores SQL Server's `RETURN` code (`-1` timeout, `-2` cancel, `-3` deadlock, `-999` error), allowing quota checks to proceed without holding the lock if `sp_getapplock` times out.
3. **MEDIUM — Unscanned File Download Not Gated by `RequireMalwareScan`**:
   - **Location**: `src/EduScope.Infrastructure/Services/FileStorageService.cs:310-325`
   - **Root Cause**: `GetAuthorizedFileAsync` blocks `Quarantined` and `ScanFailed`, but permits `Pending` or `UnscannedDevOnly` even when `RequireMalwareScan` is `true`.

---

## 5. HTTP and SQL Reproduction Evidence
- **IDOR / PlatformAdmin / CSRF / Rate Limiting / Quota / Fail-Closed Scan**: Verified via `tests/EduScope.IntegrationTests/Phase91SecurityHardeningIntegrationTests.cs` (`8/8` passing) and `EduScopeDb_New` SQL state checks.
- **Demo Login Bypass**: Confirmed by static code inspection of `AuthController.cs:88`.

---

## 6. Tenant / Role Authorization Matrix
- Verified `PlatformAdmin`, `Owner`, `Principal`, `Coordinator`, `Teacher` boundaries across `OrganizationsController`, `CoordinatorScopesController`, `DashboardService`, `CorrectiveActionService`, `AssessmentExecutionService`, and `TeacherFormService`.

---

## 7. File Quota Concurrency and Rollback Results
- `Evidence_ConcurrentUploads_CannotExceedTenantQuota_UnderSqlAppLock` passed (`4` parallel `6 KB` uploads under `15 KB` remaining quota -> `2` succeeded, `2` rejected, SQL total `<=` quota).
- **Gap**: `sp_getapplock` return code must be captured and checked (`>= 0`) to guarantee fail-closed behavior on lock timeout.

---

## 8. Malware Scan State-Machine Findings
- `FileAttachment.MalwareScanStatus` (`Pending`, `Clean`, `Quarantined`, `ScanFailed`, `UnscannedDevOnly`) accurately distinguishes scanned vs unscanned files.
- `SaveFileAsync` fails closed when `RequireMalwareScan` is `true` and `WasScanned == false`.

---

## 9. Live ClamAV Verification Status
- **NOT VERIFIED**: No ClamAV (`clamd`) daemon is installed or running in this environment. `ClamAvFileMalwareScanner` is verified by code inspection only; live `EICAR` detection requires an operational `clamd` instance.

---

## 10. Authentication / Rate-Limiting and Demo-Login Security Findings
- Identity lockout (`10` attempts / `15 min`), unified `"Invalid credentials."` / `"Invalid or expired password reset link."`, and `429` + `Retry-After` verified.
- **Note**: `login:{ip}` (`60/min`) is per-process in-memory; distributed multi-node deployments require shared Redis/SQL rate-limit counters.
- **Blocking**: `EnableDemoQuickLogin` must be explicitly blocked when `_environment.IsProduction()`.

---

## 11. CSRF / XSS / CSP / CORS Findings
- CSRF `[ValidateAntiForgeryToken]` verified on `TasksController`, `TemplatesController.PreviewCalculate`, and `POST /auth/logout`.
- XSS sinks in `Tasks/Details.cshtml` and `Students/Index.cshtml` escaped.
- CSP (`frame-ancestors 'none'`, `object-src 'none'`, dynamic `connect-src`) and restricted CORS verified. (`'unsafe-inline'` remains for existing Razor inline scripts/styles.)

---

## 12. Production Configuration and Proxy Findings
- `JwtSettings:Secret` fails closed in non-Dev/Testing if missing or using the dev fallback.
- `CookieSecurePolicy.Always` enforced in non-Dev/Testing.
- `ForwardedHeadersOptions` defaults to loopback proxies unless `KnownProxies`/`KnownNetworks` are configured.

---

## 13. Audit / Support Regression Results
- All Phase 8.4 `Phase84AuditTrailAndSupportAccessIntegrationTests` passed within the `343/343` integration run.

---

## 14. NuGet and Static-Security Scan Outcomes
- `dotnet list EduScope.slnx package --vulnerable --include-transitive`: **NOT VERIFIED** (timed out waiting on external NuGet feed; `0` new packages added since `2a61137`).
- Source grep confirmed zero raw SQL string interpolation.

---

## 15. Unit and SQL Integration Test Totals
- **Unit Tests**: **206 / 206 Passed**.
- **SQL Server Integration Tests**: **343 / 343 Passed**.

---

## 16. Browser QA Results and Coverage Gaps
- Completion report browser QA verified Principal, Coordinator (CSRF draft save), Teacher (`403` boundary), PlatformAdmin, `POST /auth/logout`, `0` CSP violations, `0` console errors, `320px`/`1280px` overflow.
- **Coverage Gaps**: Evidence upload/download UI journey (`EVIDENCE-QA-01`), live ClamAV `EICAR` upload, and interactive password-reset email/link flow were not executed in the browser during this audit.

---

## 17. Protected Database and Historical-File Verification
- `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` confirmed `ONLINE` and untouched (`EduScopeDb_New` at `20261206170811_Phase63CorrectiveActionsTracker`).

---

## 18. Outstanding Operational Prerequisites and Deferred Work
- Provision ClamAV (`clamd`) in Production (`EVIDENCE-DEBT-02`).
- Configure Production `JwtSettings:Secret`, `Cors:AllowedOrigins`, and `ForwardedHeaders` proxies.
- `EVIDENCE-DEBT-03` (background orphan cleanup) remains disabled by default; `EVIDENCE-DEBT-04` optional; `EVIDENCE-QA-01` remains open.

---

## 19. Suggested Minimal Remediation for Confirmed Blockers
1. **Block Demo Login in Production**: In `AuthController.cs:88` and `_Layout.cshtml:26`, enforce `!_environment.IsProduction() && (_environment.IsDevelopment() || _configuration.GetValue<bool>("EnableDemoQuickLogin"))`.
2. **Check `sp_getapplock` Return Code**: Capture `@rc = sp_getapplock(...)` via an output `SqlParameter` in `FileStorageService.cs` and throw `InvalidOperationException` if `rc < 0`.
3. **Gate Unscanned Downloads in Production**: In `FileStorageService.GetAuthorizedFileAsync`, block `Pending` and `UnscannedDevOnly` when `RequireMalwareScan` is `true` (preserving historical pre-TSK-901 files only if explicitly grandfathered).

---

## 20. Final Verdict
**NOT READY** — Do not merge `feature/phase-9-1-security-hardening` into `main` or mark `TSK-901` Done until the minimal remediations in Section 19 are applied and verified.
