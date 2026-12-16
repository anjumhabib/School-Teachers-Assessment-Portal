# EduScope — TSK-901 Security Blocker Remediation Report

- **Task ID**: `TSK-901` — Security & Penetration Hardening
- **Feature Branch**: `feature/phase-9-1-security-hardening`
- **Audited Commit**: `81d46354e1147d150d7df6503db807892ba2f97f`
- **Accepted `main` Baseline**: `2a611374e4f13c3ebec77d604b19da68be29dce5`
- **Preserved Pre-Acceptance Audit**: `docs/EDUSCOPE_PHASE_9_1_PRE_ACCEPTANCE_SECURITY_AUDIT.md` (untouched)
- **Date**: 2026-12-16
- **Final Verdict**: **READY FOR ACCEPTANCE**

---

## 1. B1 — Production Demo-Login Bypass Remediation
- **Root Cause**: `AuthController.cs` (`SwitchDemo`) and `_Layout.cshtml` evaluated `IsDevelopment() || EnableDemoQuickLogin`, while `Login.cshtml` rendered the 1-click demo persona grid unconditionally.
- **Exact Fix**:
  - Added `AuthController.IsDemoQuickLoginAllowed(IWebHostEnvironment, IConfiguration)` in `src/EduScope.Web/Controllers/AuthController.cs`:
    - Unconditionally returns `false` when `IsProduction()` or `IsStaging()`, regardless of `EnableDemoQuickLogin`.
    - Returns `true` in `Development` (unless `EnableDemoQuickLogin` is explicitly `false`) and in `Testing` only when `EnableDemoQuickLogin == true`.
  - Rejected unknown/forged `persona` values (`400 BadRequest`) instead of falling back to `nadia@greenfield.edu.pk`.
  - Gated demo UI in both `src/EduScope.Web/Views/Shared/_Layout.cshtml` and `src/EduScope.Web/Views/Auth/Login.cshtml` using `AuthController.IsDemoQuickLoginAllowed(...)`.
- **Mandatory Production-Mode Test**: `B1_DemoLogin_UnconditionallyDeniedInProductionAndStaging_EvenWhenFlagTrue` (`Production` and `Staging` with `EnableDemoQuickLogin = "true"`):
  - `GET /auth/login` hides `/auth/switch-demo`.
  - `GET /auth/switch-demo?persona=admin` and `POST /auth/switch-demo?persona=admin` return `404 NotFound` with zero `EduScope.Auth` cookies.

## 2. B2 — SQL Server `sp_getapplock` Return Code Remediation
- **Root Cause**: `FileStorageService.cs` called `ExecuteSqlRawAsync("EXEC sp_getapplock ...")`, discarding SQL Server's `RETURN` code (`-1` timeout, `-2` cancel, `-3` deadlock, `-999` error).
- **Exact Fix**:
  - Added `QuotaLockTimeoutMs` (default `10000`) to `src/EduScope.Infrastructure/Storage/StorageOptions.cs`.
  - Updated `src/EduScope.Infrastructure/Services/FileStorageService.cs` to capture `@rc` via `SqlParameter("@rc", SqlDbType.Int) { Direction = ParameterDirection.Output }` from `EXEC @rc = sp_getapplock ...` and abort with `InvalidOperationException` before physical file save or DB insert whenever `rc < 0`.
- **Mandatory Lock-Timeout Test**: `B2_SqlAppLockTimeout_AbortsUploadBeforeDbInsert_AndRetrySucceedsAfterLockRelease`:
  - Held `sp_getapplock` on an independent `SqlConnection` transaction; `SaveFileAsync` (`QuotaLockTimeoutMs = 250`) threw `InvalidOperationException` (`status -1`), SQL `FileAttachments` count remained unchanged, and retry after lock release succeeded.

## 3. B3 — Malware Scan Status Enforcement on Downloads
- **Root Cause**: `FileStorageService.GetAuthorizedFileAsync` blocked `Quarantined` and `ScanFailed`, but did not block `Pending` or `UnscannedDevOnly` when `RequireMalwareScan = true`.
- **Exact Fix**:
  - In `src/EduScope.Infrastructure/Services/FileStorageService.cs`, when `RequireMalwareScan` is `true` (default outside Development/Testing), `GetAuthorizedFileAsync` now requires `Enum.IsDefined(attachment.MalwareScanStatus) && attachment.MalwareScanStatus == MalwareScanStatus.Clean`, denying `Pending`, `Quarantined`, `ScanFailed`, `UnscannedDevOnly`, and unknown states with `EvidenceFile.UnscannedAccessBlocked` audit logging.
  - Historical pre-TSK-901 attachments without a `Clean` scan are denied when `RequireMalwareScan = true` (requiring a controlled rescan rather than silent grandfathering).
- **Mandatory Status Tests**: `B3_Download_RequireMalwareScan_AllowsCleanOnly_AndDeniesPendingQuarantinedScanFailedUnscanned`:
  - `Clean` -> authorized stream returned; `Pending`, `Quarantined`, `ScanFailed`, `UnscannedDevOnly` -> all denied (`null`).

## 4. B4 — Live ClamAV Verification Status
- **NOT VERIFIED**: `Test-NetConnection -ComputerName 127.0.0.1 -Port 3310` returned `TcpTestSucceeded: False` (no `clamd` daemon installed in this environment). Fail-closed upload/download behavior is verified via deterministic scanner stubs. Live `clamd` provisioning remains a Production deployment prerequisite.

## 5. B5 — NuGet Vulnerability Scan Outcome
- **NOT VERIFIED**: `dotnet list EduScope.slnx package --vulnerable --include-transitive` timed out waiting on the external NuGet advisory feed in this environment (zero new NuGet packages were added in `TSK-901`; `2a61137` baseline reported `0` vulnerable packages).

## 6. Exact Source Changes & New Tests
- `src/EduScope.Web/Controllers/AuthController.cs`
- `src/EduScope.Web/Views/Shared/_Layout.cshtml`
- `src/EduScope.Web/Views/Auth/Login.cshtml`
- `src/EduScope.Infrastructure/Storage/StorageOptions.cs`
- `src/EduScope.Infrastructure/Services/FileStorageService.cs`
- `tests/EduScope.IntegrationTests/Phase91SecurityHardeningIntegrationTests.cs`:
  - `B1_DemoLogin_UnconditionallyDeniedInProductionAndStaging_EvenWhenFlagTrue` (`Production`, `Staging`)
  - `B2_SqlAppLockTimeout_AbortsUploadBeforeDbInsert_AndRetrySucceedsAfterLockRelease`
  - `B3_Download_RequireMalwareScan_AllowsCleanOnly_AndDeniesPendingQuarantinedScanFailedUnscanned`

## 7. Automated Build & Test Results (After Final Source Edit)
- **Debug Build**: `0 Warnings, 0 Errors`.
- **Release Build**: `0 Warnings, 0 Errors`.
- **Unit Tests**: **206 / 206 Passed**.
- **Focused `Phase91SecurityHardeningIntegrationTests`**: **12 / 12 Passed**.
- **Two Consecutive Full SQL Server Integration Suites** (`--no-build`, zero source changes):
  - **Run #1**: **347 / 347 Passed** (`2m 54s`).
  - **Run #2**: **347 / 347 Passed** (`2m 54s`).

## 8. Browser QA & Protected Database Safety
- Authenticated Puppeteer browser QA executed against disposable `EduScope_IT_Phase91_Remed_Browser` (dropped after run): `0` CSP violations, `0` console errors, `0` horizontal overflow at `1280px` and `320px`.
- Protected databases (`EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, `EduScope_ManualQA_PrintDebt`) remain `ONLINE` and untouched.

## 9. Feature Branch Commit SHA
- **Branch**: `feature/phase-9-1-security-hardening`
- **Commit SHA**: *(Recorded in final remediation commit on `feature/phase-9-1-security-hardening`)*

## 10. Final Verdict
**READY FOR ACCEPTANCE** (`TSK-901` remains **In Review** pending formal Product Owner acceptance before merging into `main`).
