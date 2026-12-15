# EDUSCOPE — TSK-804 FINAL SECURITY ACCEPTANCE GATE
## Header-Omission, `X-Branch-Context`, and Platform-Only Audit Verification

- **Task ID**: `TSK-804`
- **Branch**: `feature/phase-8-4-audit-trail-support-access`
- **Accepted `main` Baseline**: `b9215a07450726dc82a330ac49d98df05e6bd75c`
- **Prior Remediation Commit**: `37fb59fec1a4cd6a104757385a094b2f0a8fdb32`
- **Final Security Gate Fix Commit**: `8296f909b327fd30f1337d61dc4a1b5ca1941f71`
- **Date**: 2026-12-15
- **Recommendation**: **READY FOR ACCEPTANCE**

---

## 1. Header-Omission Test Results
When `PlatformAdmin` (`admin@eduscope.app`) has an active `ReadOnly` `SupportSession` for Tenant A (`Greenfield`):

| Case | Request | HTTP Status | SQL Before == After? |
| :--- | :--- | :---: | :---: |
| 1 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with valid `X-Support-Session` | `403 Forbidden` | Yes |
| 2 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with `X-Support-Session` **omitted** | `403 Forbidden` | Yes |
| 3 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with `X-Support-Session` omitted + `X-Branch-Context` targeting Tenant A | `403 Forbidden` | Yes |
| 4 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with `X-Branch-Context` targeting Tenant B | `403 Forbidden` | Yes |
| 5 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with invalid/random `X-Support-Session` | `403 Forbidden` | Yes |
| 6 | `PUT /api/v1/schools/{gfSchoolId}/approval-policy` with freshly issued `PlatformAdmin` JWT and no `X-Support-Session` while session is active | `403 Forbidden` | Yes |
| 7 | `POST /api/v1/support-access/sessions/{id}/end` -> `SupportSession.Status = Ended` | `200 OK` | Yes (`ApprovalMode` unchanged) |

---

## 2. `X-Branch-Context` Privilege Analysis
- When a `SupportSession` is active (either via `X-Support-Session` or automatically bound by `CurrentTenantContext.ResolveActiveSupportSession()`):
  - `CurrentTenantContext.ResolveActiveBranchId()` restricts `X-Branch-Context` to branches within `support.TargetTenantId` (and `support.TargetSchoolId` if set). Forged or cross-tenant `X-Branch-Context` (e.g., Tenant B) is ignored.
  - `ReadOnlySupportModeMiddleware` and `EduScopeDbContext.EnforceReadOnlySupportSession()` block all tenant-scoped mutations regardless of `X-Branch-Context`.
- Outside a `SupportSession`, `StaffDebt01` compatibility (`X-Branch-Context` for `PlatformAdmin` staff management) remains preserved.

---

## 3. Platform-Only Audit Privacy Verification
- `PlatformAdmin` without an active `SupportSession`:
  - `GET /api/v1/audit` returns only `TenantId == null` platform-level entries (zero tenant-scoped `AuditLogs`).
  - `GET /api/v1/audit/filters` returns empty `Schools`, `Branches`, and `Users` lists (zero tenant metadata).
  - Filtering by `schoolId` or `branchId` returns `403 Forbidden`.

---

## 4. Confirmed Defect and Exact Fix
- **Confirmed Defect**: Previously, `CurrentTenantContext.ResolveActiveSupportSession()` only checked `Request.Headers["X-Support-Session"]`. Omitting `X-Support-Session` (or using a fresh JWT without the header) caused `SupportSessionId` to be `null`, bypassing `ReadOnlySupportModeMiddleware` and `EduScopeDbContext.EnforceReadOnlySupportSession()`.
- **Exact Fix (`src/EduScope.Infrastructure/Services/CurrentTenantContext.cs`)**:
  - When `X-Support-Session` is omitted by an authenticated, active `PlatformAdmin`, `ResolveActiveSupportSession()` now queries `SupportSessions` in SQL Server for any active, unexpired (`ExpiresAtUtc > UtcNow`) `SupportSession` owned by that `PlatformAdminUserId` and binds to it automatically.

---

## 5. SQL / HTTP Evidence
- Verified in `FinalSecurityGate_HeaderOmission_AndBranchContext_CannotBypassActiveReadOnlySupportSession` ([Phase84AuditTrailAndSupportAccessIntegrationTests.cs](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/tests/EduScope.IntegrationTests/Phase84AuditTrailAndSupportAccessIntegrationTests.cs)):
  - All 6 unauthorized mutation attempts returned `403 Forbidden`.
  - `Schools.ApprovalMode` in SQL Server remained unchanged before and after all 6 attempts.

---

## 6. Complete Test Results
- **Debug Build**: `0 Errors, 0 Warnings` (`dotnet build EduScope.slnx --configuration Debug -m:1`).
- **Release Build**: `0 Errors, 0 Warnings` (`dotnet build EduScope.slnx --configuration Release -m:1 --no-restore`).
- **Unit Tests**: `206/206 Passed`.
- **Focused Security Integration Tests**: `8/8 Passed` (`Phase84AuditTrailAndSupportAccessIntegrationTests`).
- **Two Consecutive Full SQL Server Integration Suites** (zero source changes between runs):
  - **Run #1**: `335/335 Passed` (`0 Failed, 0 Skipped`, `3m 04s`).
  - **Run #2**: `335/335 Passed` (`0 Failed, 0 Skipped`, `3m 04s`).
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` remain strictly untouched.

---

## 7. Final Feature Branch Commit
- **Branch**: `feature/phase-8-4-audit-trail-support-access`
- **Commit SHA**: `8296f909b327fd30f1337d61dc4a1b5ca1941f71`

---

## 8. Recommendation
**READY FOR ACCEPTANCE**
