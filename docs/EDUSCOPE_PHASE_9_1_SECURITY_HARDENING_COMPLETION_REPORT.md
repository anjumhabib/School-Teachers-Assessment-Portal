# EduScope — Phase 9.1 Security & Penetration Hardening Completion Report (`TSK-901`)

- **Task ID**: `TSK-901` — Security & Penetration Hardening
- **Feature Branch**: `feature/phase-9-1-security-hardening`
- **Accepted `main` Baseline**: `2a611374e4f13c3ebec77d604b19da68be29dce5`
- **Date**: 2026-12-15
- **Recommendation**: **READY FOR ACCEPTANCE** (TSK-901 application-layer hardening complete; production deployment prerequisites explicitly disclosed in Section 15)

---

## 1. Endpoint and Attack-Surface Inventory

All **26** `EduScope.Api` (`/api/v1/*`) controllers and **22** `EduScope.Web` MVC controllers were inventoried from source:

- **API (`/api/v1/*`, JWT Bearer)**:
  - Anonymous: `POST /api/v1/auth/login`, `POST /api/v1/auth/reset-password`, `GET /api/v1/health`.
  - Authenticated (`[Authorize]` + role/tenant/branch/ownership checks): `Academic`, `AssessmentAssignments`, `AssessmentReviews`, `Assessments`, `AssessmentTemplates`, `Attachments`, `Audit`, `Branches`, `CoordinatorScopes`, `CorrectiveActions`, `Dashboard`, `Notifications`, `Observations`, `Organizations`, `Packages`, `Reports`, `Schools`, `Staff`, `Students`, `Subscriptions`, `SupportAccess`, `Tasks`, `TeacherForms`.
- **Web MVC (`EduScope.Auth` Cookie + Antiforgery)**:
  - Anonymous: `GET/POST /auth/login`, `GET/POST /auth/reset-password`, `GET /auth/access-denied`, `GET/POST /auth/switch-demo` (strictly Development / `EnableDemoQuickLogin` only).
  - Authenticated (`[Authorize]` + `[ValidateAntiForgeryToken]` on all mutations): `Academic`, `Analytics`, `Assessments`, `Assignments`, `Attachments`, `Audit`, `Auth/Logout` (`POST`-only), `Calendar`, `CorrectiveActions`, `Dashboard`, `Home`, `Notifications`, `Observations`, `Platform`, `Reports`, `Reviews`, `Settings`, `Staff`, `Students`, `Tasks`, `TeacherForms`, `Templates`.

---

## 2. Before / After Role Authorization Matrix

| Surface / Endpoint | Before TSK-901 | After TSK-901 |
| :--- | :--- | :--- |
| `PUT /api/v1/organizations/{id}` | `[Authorize]` only; any user in tenant could update org profile | `[Authorize(Roles = "PlatformAdmin,Owner")]` + `TenantService` role guard (`403 Forbidden`) |
| `GET /api/v1/coordinatorscopes/summary/{userId}` | Any user; `DomainUsers.IgnoreQueryFilters()` leaked foreign tenant `FullName` | Supervisors or self only (`403`); membership scoped to active `TenantId` (`404`) |
| `GET /api/v1/coordinatorscopes/check-evaluation` | Any authenticated user (including Teacher) | Restricted to supervisory/coordinator roles |
| `PlatformAdmin` without `SupportSession` (`Dashboard`, `CorrectiveActions`, `Tasks`, `Assessments`, `TeacherForms`) | `EduScopeDbContext` query filter allowed `IsPlatformAdmin` with `TenantId == Guid.Empty` | Fail-closed when `TenantId == Guid.Empty` (empty dashboard/list or `404 NotFound`) |
| `POST /tasks/{id}/draft`, `/submit`, `/batch-draft`, `/batch-submit` (Web) | Missing `[ValidateAntiForgeryToken]` | `[ValidateAntiForgeryToken]` enforced + `RequestVerificationToken` header in `Details.cshtml` |
| `POST /templates/preview-calculate` (Web) | `[IgnoreAntiforgeryToken]` | `[ValidateAntiForgeryToken]` enforced + `RequestVerificationToken` header in `Preview.cshtml` |
| `/auth/logout` (Web) | `GET` and `POST` without `[ValidateAntiForgeryToken]` | `POST`-only with `[ValidateAntiForgeryToken]`; `GET` returns `405 MethodNotAllowed` |

---

## 3. Threat Model & Test Methodology

Reviewed against **OWASP ASVS** and **OWASP API Security Top 10**:
- **Broken Object Level Authorization / IDOR (API1)**: Horizontal cross-tenant, cross-school, cross-branch, and cross-user ID manipulation in URLs and JSON bodies.
- **Broken Authentication & Abuse (API2)**: Brute-force login, password-reset enumeration/abuse, JWT secret fallback, cookie `SecurePolicy`.
- **Broken Function Level Authorization (API5)**: Vertical privilege escalation (`Teacher` calling Org/Scope admin endpoints; `PlatformAdmin` bypassing `SupportSession`).
- **CSRF & XSS (ASVS V4/V5)**: Missing antiforgery tokens, GET side effects, unescaped `innerHTML` sinks, missing CSP/security headers.
- **Unrestricted Resource Consumption & File Upload Security (API4 / ASVS V12)**: Concurrent quota race (`EVIDENCE-DEBT-01`), unscanned file admission (`EVIDENCE-DEBT-02`).

---

## 4. Confirmed Vulnerabilities & Reproduction Evidence

1. **CRITICAL — Horizontal/Vertical Privilege Escalation (`PUT /api/v1/organizations/{id}`)**: Any authenticated user (e.g., `Teacher`) in Tenant A could update Tenant A's `Name`, `PrimaryContactEmail`, and `TimeZoneId`.
2. **HIGH — Cross-Tenant Staff Name Disclosure (`GET /api/v1/coordinatorscopes/summary/{userId}`)**: Querying a foreign tenant's `userId` returned `200 OK` with `CoordinatorName` populated from `DomainUsers.IgnoreQueryFilters()`.
3. **HIGH — `PlatformAdmin` Without Support Context Accessing Tenant Data**: `DashboardService`, `CorrectiveActionService`, `AssessmentExecutionService`, and `TeacherFormService` allowed `IsPlatformAdmin` queries when `TenantId == Guid.Empty`.
4. **HIGH — Missing CSRF Protection on MVC Mutations**: `TasksController` (`draft`, `submit`, `batch-draft`, `batch-submit`), `TemplatesController` (`preview-calculate` had `[IgnoreAntiforgeryToken]`), and `AuthController` (`GET /auth/logout`, `POST /auth/logout` without antiforgery).
5. **HIGH — Stored/Reflected XSS Sinks in Razor/JS**: Unescaped `curInst.targetName` and `msg` in `Tasks/Details.cshtml` `innerHTML`, and unescaped `sessionName`, `fullSectionName`, `status`, `transferReason`, `err` in `Students/Index.cshtml` `innerHTML`.
6. **HIGH — Missing Rate Limiting, Identity Lockout & Account Enumeration**: `lockoutOnFailure: false`, distinct `"Invalid credentials or account is inactive."` vs `"Invalid credentials."`, no rate limiter on login/reset/uploads.
7. **HIGH — Missing CSP & Security Headers + Wildcard CORS + Dev JWT Fallback**: `EduScope.Web` and `EduScope.Api` lacked CSP, `X-Frame-Options`, `X-Content-Type-Options`; API used `AllowAnyOrigin()`; Production startup did not reject the dev JWT fallback key.
8. **HIGH — Evidence Quota Race (`EVIDENCE-DEBT-01`) & Fail-Open Malware Hook (`EVIDENCE-DEBT-02`)**: Non-atomic `SumAsync` allowed concurrent uploads to exceed `TenantQuotaBytes`; `NoOpFileMalwareScanner` permitted unscanned uploads even outside Development.

---

## 5. Exact Fixes and Source Locations

- **IDOR & PlatformAdmin Isolation**:
  - `src/EduScope.Api/Controllers/v1/OrganizationsController.cs` (`[Authorize(Roles = "PlatformAdmin,Owner")]`)
  - `src/EduScope.Infrastructure/Services/TenantService.cs` (`UpdateOrganizationAsync` role guard)
  - `src/EduScope.Api/Controllers/v1/CoordinatorScopesController.cs` & `src/EduScope.Infrastructure/Services/CoordinatorScopeService.cs`
  - `src/EduScope.Infrastructure/Services/DashboardService.cs`
  - `src/EduScope.Infrastructure/Services/CorrectiveActionService.cs`
  - `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs`
  - `src/EduScope.Infrastructure/Services/TeacherFormService.cs`
- **CSRF & XSS**:
  - `src/EduScope.Web/Controllers/TasksController.cs` & `src/EduScope.Web/Views/Tasks/Details.cshtml`
  - `src/EduScope.Web/Controllers/TemplatesController.cs` & `src/EduScope.Web/Views/Templates/Preview.cshtml`
  - `src/EduScope.Web/Controllers/AuthController.cs` & `src/EduScope.Web/Views/Shared/_Layout.cshtml`
  - `src/EduScope.Web/Views/Students/Index.cshtml`
- **Auth, Rate Limiting, CORS, JWT, CSP & Headers**:
  - `src/EduScope.Infrastructure/DependencyInjection.cs` (Identity lockout + conditional `ClamAvFileMalwareScanner`)
  - `src/EduScope.Api/Controllers/v1/AuthController.cs` (unified non-enumerating errors, `lockoutOnFailure: true`, `[EnableRateLimiting]`)
  - `src/EduScope.Api/Controllers/v1/HealthController.cs` (hide `environment` outside Development)
  - `src/EduScope.Api/Controllers/v1/AttachmentsController.cs` (`[EnableRateLimiting("upload-heavy")]`)
  - `src/EduScope.Api/Program.cs` (Production JWT secret fail-closed, restricted CORS, `AddRateLimiter`, `ForwardedHeaders`, security headers)
  - `src/EduScope.Web/Program.cs` (dynamic `connect-src` CSP, security headers, cookie `SecurePolicy.Always` in non-Dev/Test, `AddRateLimiter`)
- **Evidence Hardening**:
  - `src/EduScope.Domain/Entities/Storage/FileAttachment.cs` (`MalwareScanStatus`, `MalwareScannerName`, `ScannedAtUtc`)
  - `src/EduScope.Infrastructure/Storage/StorageOptions.cs` & `src/EduScope.Infrastructure/Storage/ClamAvFileMalwareScanner.cs`
  - `src/EduScope.Infrastructure/Services/FileStorageService.cs` (`CreateExecutionStrategy` + SQL Server per-tenant `sp_getapplock`, fail-closed scan gate, quarantined download block, `Schools.LogoFileId` orphan exclusion)

---

## 6. IDOR / CSRF / XSS Testing Results

- Verified in `tests/EduScope.IntegrationTests/Phase91SecurityHardeningIntegrationTests.cs`:
  - `Idor_NonOwner_CannotUpdateOwnOrganization_AndSqlRemainsUnchanged`: `403 Forbidden`, SQL `Tenants.Name` unchanged.
  - `Idor_CrossTenantCoordinatorScopeSummary_DoesNotLeakForeignUserName`: `404 NotFound` cross-tenant, `403 Forbidden` for same-tenant Teacher.
  - `PlatformAdmin_WithoutSupportContext_CannotReadTenantDataAcrossModules`: empty dashboard/corrective-actions, `404` on direct IDs.
  - `WebSecurity_CsrfMissingToken_RejectedOnTaskDraftSubmitPreviewAndLogout_AndSecurityHeadersPresent`: `400 BadRequest` on all 4 missing-token POSTs, `405` on `GET /auth/logout`, CSP/XFO/nosniff headers verified.
- XSS sinks in `Tasks/Details.cshtml` and `Students/Index.cshtml` escaped via `escapeHtmlStr` / `textContent`.

---

## 7. Authentication and Rate-Limiting Results

- `Auth_LoginAndPasswordReset_DoNotEnumerateAccounts_AndHealthHidesEnvironmentInProduction`: **PASS** (identical `"Invalid credentials."` and `"Invalid or expired password reset link."`).
- `RateLimiting_LoginAbuseReturns429WithRetryAfter`: **PASS** (`429 TooManyRequests` + `Retry-After` header).
- School-NAT-safe defaults: `LoginPermitLimit = 60/min` per IP + per-account Identity lockout (`10` attempts / `15 min`).

---

## 8. Evidence Malware Scanning & Quota Safety Status

- **`EVIDENCE-DEBT-01` (Resolved)**: Per-tenant SQL Server `sp_getapplock` (`EduScope_StorageQuota_{tenantId:N}`, `Exclusive`, `Transaction`) inside `CreateExecutionStrategy()` prevents concurrent uploads from exceeding `TenantQuotaBytes` without global locks. Verified by `Evidence_ConcurrentUploads_CannotExceedTenantQuota_UnderSqlAppLock` (4 parallel 6 KB uploads under 15 KB remaining quota -> 2 succeed, 2 rejected, total `<=` quota).
- **`EVIDENCE-DEBT-02` (Application Controls Complete; External AV Prerequisite Remaining)**: Implemented `ClamAvFileMalwareScanner` (`zINSTREAM\0`), `MalwareScanStatus` persistence, download blocking for `Quarantined`/`ScanFailed`, and fail-closed `RequireMalwareScan` enforcement (defaults `true` outside Dev/Testing). Verified by `Evidence_RequireMalwareScan_FailsClosed_WhenScannerDidNotScan`.
- **`EVIDENCE-DEBT-03` (Safeguarded)**: Added `Schools.LogoFileId` exclusion to `CleanupOrphanedFilesAsync` and explicit opt-in `EnableOrphanCleanupBackgroundJob = false` default.

---

## 9. Support Access / Audit Regression Findings

- All Phase 8.4 `Phase84AuditTrailAndSupportAccessIntegrationTests` (`AppendOnly`, `ReadOnly` support mode, header-omission, `X-Branch-Context`, platform-only audit) preserved **100% Green**.
- `PlatformAdmin` without an active `SupportSession` is now additionally blocked from reading tenant `Dashboard`, `CorrectiveActions`, `Tasks`, `Assessments`, and `TeacherForms`.

---

## 10. Static Analysis & Package / Secret Scanning Results

- Source scan verified zero raw SQL string interpolation (`FromSql` / `ExecuteSqlRaw` with user input; only parameterized `sp_getapplock` and static `DatabaseSeeder` SQL).
- `JwtSettings:Secret` dev fallback is now rejected at startup in non-Development/non-Testing environments.
- Demo quick-login (`/auth/switch-demo`) remains strictly gated by `IsDevelopment() || EnableDemoQuickLogin == true`.
- Note: `dotnet list package --vulnerable` timed out waiting on external NuGet feed in this environment (0 vulnerable packages were reported in the TSK-804 baseline `2a61137`, and zero new NuGet packages were added in TSK-901).

---

## 11. Unit & SQL Server Integration Test Totals

- **Debug Build**: `0 Warnings, 0 Errors`.
- **Release Build**: `0 Warnings, 0 Errors`.
- **Unit Tests**: **206 / 206 Passed**.
- **SQL Server Integration Tests** (two consecutive runs after final code edit, `--no-build`, zero source changes):
  - **Run #1**: **343 / 343 Passed** (`335` baseline + `8` new `Phase91SecurityHardeningIntegrationTests`).
  - **Run #2**: **343 / 343 Passed**.

---

## 12. Browser Verification Results

- Executed against live `EduScope.Api` + `EduScope.Web` on disposable `EduScope_IT_Phase91_Browser` (dropped after run):
  - Security headers (`Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`) verified.
  - Principal (`/dashboard`, `/assignments`, `/reviews`, `/audit`, `/settings`): `200 OK`, `0` horizontal overflow at `1280px` and `320px`.
  - Coordinator (`/tasks/{id}`): Save Draft with `RequestVerificationToken` CSRF header -> `200 OK`.
  - Teacher (`/teacher-forms`, `/observations`, `/assignments` -> `403`).
  - PlatformAdmin (`/platform`, `/audit`) + `POST /auth/logout` sidebar button.
  - **CSP Violations**: `0` | **Console Errors**: `0`.

---

## 13. Migration / Schema Impact

- Additive migration: `src/EduScope.Infrastructure/Migrations/20261215183514_Phase91SecurityHardening.cs`
  - Adds `MalwareScanStatus` (`int`, default `0`), `MalwareScannerName` (`nvarchar(100)` nullable), `ScannedAtUtc` (`datetime2` nullable) to `FileAttachments`.
- Idempotent SQL script: `docs/migrations/20261215_Phase91SecurityHardening_Idempotent.sql`.
- **Not applied** to any persistent database.

---

## 14. Protected Database & Historical File Verification

- Confirmed `ONLINE` and strictly untouched:
  - `EduScopeDb`
  - `EduScopeDb_New` (latest migration remains `20261206170811_Phase63CorrectiveActionsTracker`)
  - `EduScope_IT_20261130_074913_77806c05`
  - `EduScope_ManualQA_PrintDebt`
- Historical `App_Data/uploads` files preserved untouched.

---

## 15. Production Security Prerequisites & Blockers

Before deploying to Production:
1. **Malware Scanner Service (`EVIDENCE-DEBT-02`)**: Deploy a ClamAV (`clamd`) service reachable by `EduScope.Api` and configure `Storage:MalwareScannerProvider = "ClamAv"`, `Storage:ClamAvHost`, and `Storage:ClamAvPort`. With `RequireMalwareScan` defaulting to `true` in Production, uploads will fail closed until `clamd` is operational.
2. **JWT Signing Key**: Configure a cryptographically strong `JwtSettings:Secret` (>= 32 chars, not the dev key) via environment variables / secret store; startup will fail closed otherwise.
3. **CORS Origins**: Configure `Cors:AllowedOrigins` with the exact production Web origin(s).
4. **HTTPS & Reverse Proxy**: Terminate TLS with valid certificates and configure `ForwardedHeaders:KnownProxies` / `KnownNetworks` if behind IIS/Nginx.

---

## 16. Visual Studio 2026 F5 Testing Instructions

1. Ensure `EduScope.slnLaunch` launches `EduScope.Api` and `EduScope.Web` together.
2. Press **F5** in Development mode (`ASPNETCORE_ENVIRONMENT=Development`).
3. Note: In Development, `RequireMalwareScan` defaults to `false` (recording `UnscannedDevOnly`), `JwtSettings:Secret` uses `appsettings.json`, and demo persona switching remains enabled.

---

## 17. Remaining Security Risks & Deferred Items

- External ClamAV (`clamd`) daemon provisioning in production environment (`EVIDENCE-DEBT-02` infrastructure prerequisite).
- External SMTP / SIEM / WORM audit archival (carried from Phase 8.1 / 8.4).
- `UX-DEBT-01`, `PRINT-COS-01..02`, `P73-UX-01..05`, `P73-PERF-01` (`TSK-902`), `TEACHER-FORMS-ENH-01`.

---

## 18. Feature Branch Commit SHA

- **Branch**: `feature/phase-9-1-security-hardening`
- **Commit SHA**: *(Recorded in final commit on `feature/phase-9-1-security-hardening`)*

---

## 19. Final Recommendation

**READY FOR ACCEPTANCE** (`TSK-901` In Review — pending formal Product Owner acceptance before merging into `main` or starting `TSK-902`).
