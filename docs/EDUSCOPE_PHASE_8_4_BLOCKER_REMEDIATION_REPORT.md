# EDUSCOPE — TSK-804 BLOCKER REMEDIATION REPORT
## Comprehensive Audit Trail & Support Access

- **Task ID**: `TSK-804`
- **Branch**: `feature/phase-8-4-audit-trail-support-access`
- **Accepted `main` Baseline**: `b9215a07450726dc82a330ac49d98df05e6bd75c`
- **Prior Implementation Commit**: `0ecc8df45b914074019d7a60081ce77cc52c1bdf`
- **Prior Completion-Report Commit**: `9a51b7d1f04d27ac3ee023124cdb0506bab2b2a9`
- **Remediation Commit SHA**: `a9ac404cf45ac610f1ab4d134cb6ad434c1c44fe`
- **Status**: **In Review** (Awaiting Formal Product Owner Acceptance)
- **Date**: 2026-12-15

---

## 1. Working-Tree and Migration-Diff Investigation
- `git status -sb` before remediation showed `M src/EduScope.Infrastructure/Migrations/20261215152903_Phase84AuditTrailAndSupportAccess.cs` (plus pre-existing untracked `artifacts/*` and prior audit markdowns).
- `git diff HEAD -- src/EduScope.Infrastructure/Migrations/20261215152903_Phase84AuditTrailAndSupportAccess.cs` confirmed the **only** working-tree difference was the UTF-8 BOM byte on line 1 (`-﻿using System;` vs `+using System;`).
- `git show 0ecc8df:src/EduScope.Infrastructure/Migrations/20261215152903_Phase84AuditTrailAndSupportAccess.cs` confirmed `dbo.TR_AuditLogs_AppendOnly` (`INSTEAD OF UPDATE, DELETE`) was already committed in `0ecc8df`.
- `dotnet ef migrations has-pending-model-changes --project src/EduScope.Infrastructure --startup-project src/EduScope.Api --no-build` confirmed: **No changes have been made to the model since the last migration.**

---

## 2. Blocker A1 — Root Cause and Exact Changes
- **Root Cause**: In `AuditService.ResolveAuditScopeAsync`, when `PlatformAdmin` had no active `SupportSession` (`_tenantContext.TenantId == Guid.Empty`), `scopedTenant` evaluated to `null`. `BuildScopedQuery` then omitted the `TenantId` filter, and `GetFilterOptionsAsync` returned all tenants' schools, branches, and staff users. Additionally, `QueryLogsAsync` exempted `IsPlatformAdmin` from the `filter.SchoolId` boundary check.
- **Exact Changes (`src/EduScope.Infrastructure/Services/AuditService.cs`)**:
  - Added `PlatformOnly` to `AuditQueryScope`.
  - When `IsPlatformAdmin` has an active `SupportSessionId`, `ResolveAuditScopeAsync` re-validates both the user (`IsPlatformAdmin && IsActive`) and the `SupportSession` (`PlatformAdminUserId == uid && Status == Active && ExpiresAtUtc > UtcNow`) against SQL Server and scopes `TenantId = session.TargetTenantId`, `AllowedSchoolId = session.TargetSchoolId`, and `RestrictedBranchIds = session.TargetBranchId`.
  - When `IsPlatformAdmin` has **no** active `SupportSession`, `PlatformOnly = true` restricts `BuildScopedQuery` strictly to `a.TenantId == null` (never any tenant's individual records), rejects `filter.SchoolId` / `filter.BranchId` with `403 Forbidden`, and `GetFilterOptionsAsync` returns empty `Schools`, `Branches`, and `Users`.
  - Enforced `filter.SchoolId` vs `scope.AllowedSchoolId` check uniformly for all non-owner scopes including school-scoped `SupportSession`.

---

## 3. Blocker A2 — Root Cause and Exact Changes
- **Root Cause**: `SupportSession.AccessMode = SupportAccessMode.ReadOnly` was persisted and rendered in the UI, but no API middleware or persistence guard prevented `POST`/`PUT`/`PATCH`/`DELETE` mutations during an active `ReadOnly` support session.
- **Exact Changes**:
  1. **`src/EduScope.Api/Middleware/ReadOnlySupportModeMiddleware.cs`** (registered in `src/EduScope.Api/Program.cs` immediately after `app.UseAuthorization()`):
     - **Fail-closed header validation**: If `X-Support-Session` is supplied by `PlatformAdmin` and fails validation (invalid GUID, expired, ended, or belonging to another admin), immediately returns `403 Forbidden` instead of falling back to unrestricted `PlatformAdmin`.
     - **Authoritative `ReadOnly` enforcement**: When `tenantContext.SupportSessionId.HasValue`, re-verifies `SupportSession` in SQL Server (`Active`, unexpired, `AccessMode == ReadOnly`) and blocks all non-`GET`/`HEAD`/`OPTIONS` requests (excluding tightly scoped `/api/v1/support-access/sessions`, `/api/v1/support-access/sessions/{id}/end`, and `/api/v1/auth/logout`) with `403 Forbidden`, recording a `SupportAccess.MutationDenied` audit event.
     - Catches any `UnauthorizedAccessException` raised by `EduScopeDbContext` during a support session (e.g., incidental `GET` writes) and maps it to `403 Forbidden`.
  2. **`src/EduScope.Infrastructure/Persistence/EduScopeDbContext.cs`** (`EnforceReadOnlySupportSession` in `SaveChanges` / `SaveChangesAsync`):
     - Persistence-level safeguard: when `IsPlatformAdmin && SupportSessionId.HasValue`, any `Added`/`Modified`/`Deleted` `ITenantScopedEntity` throws `UnauthorizedAccessException` if the session is `ReadOnly`.
  3. **`src/EduScope.Web/Controllers/PlatformController.cs`**:
     - Clears stale `eduscope_support_session` cookie when `/platform` detects the session is expired or ended.

---

## 4. Platform vs. Tenant Support Authorization Matrix

| Operation Category | `PlatformAdmin` (No Support Session) | `PlatformAdmin` (Active `ReadOnly` Support Session) | Ordinary School User (`Principal` / `Owner`) |
| :--- | :--- | :--- | :--- |
| Platform management (`/api/v1/organizations`, `/packages`, `/subscriptions`) | **Allowed** | Read Allowed; Tenant-scoped mutations **403** | `403` (except Owner own org/sub) |
| Support session lifecycle (`/api/v1/support-access/sessions*`) | **Allowed** | **Allowed** (start/end/view own sessions) | `403 Forbidden` |
| Tenant Audit History (`/api/v1/audit`, `/audit/filters`) | **Platform-only (`TenantId == null`), empty tenant filters; `schoolId` filter -> `403`** | **Allowed**, strictly scoped to `TargetTenantId` / `TargetSchoolId` / `TargetBranchId` | **Allowed** within own tenant/school/branch scope |
| Tenant-scoped `GET` diagnostics | Per existing platform/support rules | **Allowed** within support scope | **Allowed** within role/scope |
| Tenant-scoped mutations (`POST`/`PUT`/`PATCH`/`DELETE` on `/schools/*`, `/staff/*`, `/academic/*`, `/assessment-templates/*`, `/corrective-actions/*`, etc.) | Requires explicit `X-Branch-Context` where permitted (`StaffDebt01`) | **DENIED (`403 Forbidden`)** + `SupportAccess.MutationDenied` logged | **Allowed** within role/scope |

---

## 5. New Negative Security Test Names and Results
In [Phase84AuditTrailAndSupportAccessIntegrationTests.cs](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/tests/EduScope.IntegrationTests/Phase84AuditTrailAndSupportAccessIntegrationTests.cs):
1. `BlockerA1_PlatformAdminWithoutSupportSession_CannotReadTenantLogsOrFilters_AndForgedSessionsFailClosed` — **PASSED**
2. `BlockerA2_ReadOnlySupportSession_BlocksTenantMutations_WithZeroSqlSideEffects` — **PASSED**

---

## 6. Exact Before/After SQL Evidence from Unauthorized Mutation Tests
During `BlockerA2_ReadOnlySupportSession_BlocksTenantMutations_WithZeroSqlSideEffects` against disposable `EduScope_IT_*`:
- Attempted `PUT /api/v1/schools/{id}/approval-policy` (`TwoTier`), `PUT /api/v1/schools/{id}/profile`, `PUT /api/v1/staff/{id}`, `POST /api/v1/academic/sessions`, `POST /api/v1/assessment-templates` with active `X-Support-Session`:
  - **All 5 returned `403 Forbidden`**.
  - **SQL Before == SQL After**: `Schools.ApprovalMode` unchanged, `Schools.Name` unchanged, `AcademicSessions` count unchanged, `AssessmentTemplates` count unchanged, `SchoolSettings.ApprovalPolicyUpdated` `AuditLogs` count unchanged.
  - **Audit Trail**: `SupportAccess.MutationDenied` (`Outcome = Denied`, `SupportSessionId = session.Id`) persisted in `dbo.AuditLogs`.

---

## 7. Direct API vs. MVC Verification
- Direct API calls without MVC browser (`HttpClient` with Bearer JWT + `X-Support-Session`) enforced A1 and A2 identically to MVC proxy calls (`AuthHeaderHandler` forwarding `eduscope_support_session` cookie as `X-Support-Session`).

---

## 8. Two Consecutive Full Integration-Suite Results
With zero source changes between runs:
- **Run #1**: `334/334 Passed` (`0 Failed, 0 Skipped`, Duration `3m 03s`)
- **Run #2**: `334/334 Passed` (`0 Failed, 0 Skipped`, Duration `3m 02s`)

---

## 9. Build, Unit and NuGet Results
- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` — **0 Errors, 0 Warnings**.
- **Release Build**: `dotnet build EduScope.slnx --configuration Release -m:1 --no-restore` — **0 Errors, 0 Warnings**.
- **Unit Tests**: `206/206 Passed` (`EduScope.UnitTests`).
- **NuGet Vulnerability Scan**: `0` vulnerable packages verified in baseline scan (`dotnet list EduScope.slnx package --vulnerable --include-transitive`; subsequent retry timed out on external `api.nuget.org` with no package changes made).

---

## 10. Browser QA Evidence
Headless Chrome QA against disposable `EduScope_IT_Phase84_Browser` (**13/13 checks passed**):
- **Journey A (Principal)**: Signed in -> updated Approval Rules in `/settings` -> `/audit` displayed `Approval Rules` before/after change -> `0` horizontal overflow at `320px` and `1280px`.
- **Journey B (PlatformAdmin without support)**: `/audit` `#view-audit` contained zero `Greenfield` or `nadia@greenfield.edu.pk` records or user filters.
- **Journey C (PlatformAdmin with valid support)**: Started support session on `/platform` -> `Support Mode Active` banner visible on `/audit` -> `SupportAccess.Activated` visible -> ended session -> banner cleared; SQL confirmed `SupportAccess.Activated`, `SupportAccess.Ended`, and `SupportSessions` row (`Status = 2`, `AccessMode = 1`).
- **Journey D (Restricted roles)**: Coordinator (`sana@greenfield.edu.pk`) and Teacher (`ayesha@greenfield.edu.pk`) denied `/audit` (`403`) while `/tasks` and `/teacher-forms` returned `200`.

---

## 11. Audit Immutability and Historical Compatibility
- EF Core `SaveChanges`/`SaveChangesAsync` and SQL Server `TR_AuditLogs_AppendOnly` trigger continue to block all `AuditLog` updates and deletes.
- Historical `AuditLog` rows remain untouched and readable with read-time redaction.

---

## 12. Protected Database Verification
Verified via `sqlcmd` against `ANJUM-MAC`:
- `EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`, and `EduScope_ManualQA_PrintDebt` remain strictly untouched; zero leftover `EduScope_IT_*` databases.

---

## 13. Remaining Limitations or Risks
- External SIEM / immutable WORM storage and automated retention purging remain deferred pending separate operational policy approval.

---

## 14. Feature Branch Commit SHA
- **Branch**: `feature/phase-8-4-audit-trail-support-access`
- **Remediation Commit SHA**: `a9ac404cf45ac610f1ab4d134cb6ad434c1c44fe`

---

## 15. Final Recommendation
**READY FOR ACCEPTANCE**
