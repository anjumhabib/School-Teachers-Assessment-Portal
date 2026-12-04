# EduScope — Phase 6.1 (TSK-601) Completion & Full Remediation Report: Review & Multi-Tier Approval Workflow

**Status**: **TSK-601 Hotfix Implemented and Fully Regression-Tested — Awaiting Product Owner Retest.** (See also [EDUSCOPE_PHASE_6_1_MANUAL_TESTING_HOTFIX_REPORT.md](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/docs/EDUSCOPE_PHASE_6_1_MANUAL_TESTING_HOTFIX_REPORT.md) for `P61-01`–`P61-03` fixes and `62/62` Unit + `211/211` Integration test results.)
**Branch**: `feature/phase-6-1-multi-tier-approval` (branched from verified `origin/main` `0456e171140122603585131fbaf2d796bce7b95d`)
**Date**: 2026-12-04

---

## 1. Executive Summary & Remediation Highlights

Following the initial Phase 6.1 implementation, a comprehensive remediation and verification pass was executed to resolve all 11 time-dependent integration test failures, harden all-role & separation-of-duties enforcement, align the full-page `/tasks/{id}` review route with the `/reviews` drawer, verify real concurrency and pre-migration upgrade safety, and test all applicable user personas in headless Chrome.

### Documented Product Owner Decisions (Preserved for TSK-601, TSK-602, TSK-603)
1. **Approval Mode**: `SingleTier` remains the default. Optional `TwoTier` approval may be enabled at the school level.
2. **Observation Release (TSK-602)**: Auto-Release on Final Approval is the default. Manual Release may be enabled at the school level. Preserve existing teacher observation visibility behavior for eligible historical approved records.
3. **Teacher Observations (TSK-602)**: Teacher `/observations` includes only teacher-targeted observations. Student batch assessments are excluded from this module.
4. **Corrective Actions (TSK-603)**: An authorized Coordinator may verify and close a Teacher's action if appropriately scoped and not assigned to that Coordinator. An action assignee cannot verify and close their own work.

---

## 2. Root Causes & Exact Changes Made

### A. Timezone-Dependent Test Failures (11/11 Resolved)
- **Root Cause**: 11 tests in `Phase5AssignmentAndExecutionIntegrationTests.cs` (and 1 unauthorized-test payload in `Phase552SimplifiedAssignmentIntegrationTests.cs`) passed `DateTime.UtcNow.Date` as `StartDate` / `UpToDate`. Between `00:00` and `05:00` PKT, `DateTime.UtcNow.Date` is 1 calendar day behind `Pakistan Standard Time`, triggering the Phase 5.5.2 past-date guard.
- **Fix**:
  - Added injectable `TimeProvider` overloads to `SchoolDateTimeHelper.GetLocalNow(string?, TimeProvider?)` and `GetLocalToday(string?, TimeProvider?)` in `src/EduScope.Application/Common/Helpers/SchoolDateTimeHelper.cs`.
  - Updated all 16 UTC calendar-date assignments in `tests/EduScope.IntegrationTests/Phase5AssignmentAndExecutionIntegrationTests.cs` and 1 in `tests/EduScope.IntegrationTests/Phase552SimplifiedAssignmentIntegrationTests.cs` to use `SchoolDateTimeHelper.GetLocalToday("Pakistan Standard Time")`.
  - Added 11 deterministic unit tests in `tests/EduScope.UnitTests/SchoolDateTimeAndRecurrenceTests.cs` using `FixedTimeProvider` covering `23:59 PKT`, `00:01 PKT`, `02:30 PKT`, `04:59 PKT`, `05:01 PKT`, month-end, year-end, US Eastern DST, Friday-to-Monday working-day offset, weekly recurrence across year-end, and the past-date guard.

### B. Security, Multi-Role JWT & Separation-of-Duties Hardening
- **Multi-Role JWT Claims (`src/EduScope.Api/Controllers/v1/AuthController.cs`)**: `Login` previously emitted only `roles.FirstOrDefault()` in `ClaimTypes.Role`. Updated to emit all assigned roles so multi-role users (e.g., `SeniorCoordinator` + `Principal`) are accurately evaluated.
- **Privileged Tier & Separation-of-Duties Enforcement (`src/EduScope.Infrastructure/Services/AssessmentReviewService.cs`)**:
  - Removed the `PlatformAdmin` bypass on No Self-Approval and No Self-Return — all roles including `PlatformAdmin` are blocked (`400 BadRequest`) from approving or returning their own evaluations.
  - Restricted `Owner` and `PlatformAdmin` from bypassing Tier 1 in `TwoTier` mode (`GetPendingReviewsAsync` and `CanActOnCurrentTier` restrict them to Tier 2 unless they explicitly hold a Tier 1 role).
  - Added `IsSameTier1ApproverInCurrentCycle` in `GetReviewDetailAsync` and `ApproveAssessmentAsync` so a multi-role user who approves Tier 1 cannot also approve Tier 2 in the same review cycle (`403 Forbidden`).
- **Full-Page Review Alignment (`src/EduScope.Web/Views/Tasks/Details.cshtml`)**:
  - Aligned `/tasks/{id}` supervisor action bar and callout with `RequiredApprovalTiers`, `CurrentApprovalTier`, `ApprovalStatusLabel`, and tier-specific role checks, displaying `#callout-supervisor-readonly-tier` when the current user cannot act on the active tier.

### C. Complete List of Changed Files
- **Domain & Persistence**: `DomainEnums.cs`, `TenancyEntities.cs`, `AssessmentEntities.cs`, `EduScopeDbContext.cs`, `20261203190722_Phase6MultiTierApproval.cs` (+ Designer & ModelSnapshot), `docs/migrations/20261203190722_Phase6MultiTierApproval_Idempotent.sql`.
- **Application & Contracts**: `SchoolDateTimeHelper.cs`, `ISchoolBranchService.cs`, `SchoolBranchContracts.cs`, `TaskContracts.cs`.
- **Infrastructure**: `SchoolBranchService.cs`, `AssessmentExecutionService.cs`, `AssessmentReviewService.cs`, `DashboardService.cs`.
- **API & Web**: `AuthController.cs`, `SchoolsController.cs`, `IEduScopeApiClient.cs`, `EduScopeApiClient.cs`, `ReviewsController.cs`, `SettingsController.cs`, `Views/Reviews/Index.cshtml`, `Views/Settings/Index.cshtml`, `Views/Tasks/Details.cshtml`.
- **Tests & Docs**: `tests/EduScope.UnitTests/SchoolDateTimeAndRecurrenceTests.cs`, `tests/EduScope.IntegrationTests/Phase5AssignmentAndExecutionIntegrationTests.cs`, `tests/EduScope.IntegrationTests/Phase552SimplifiedAssignmentIntegrationTests.cs`, `tests/EduScope.IntegrationTests/Phase61MultiTierApprovalIntegrationTests.cs`, `tests/EduScope.IntegrationTests/Phase61RoleSecurityAndMigrationTests.cs`, `TASKS.md`, `PROGRESS.md`, `CHANGELOG.md`, `docs/EDUSCOPE_PHASE_6_1_MULTI_TIER_APPROVAL_COMPLETION_REPORT.md`.

---

## 3. Approval Flow & All-Role Permission Matrix

```mermaid
flowchart LR
    D[Draft / Returned] -->|Coordinator Submits| S["Submitted (Tier 1)"]
    S -->|SingleTier Policy| A1["Approved (Final)"]
    S -->|TwoTier: SeniorCoord / HOD Approves| UR["UnderReview (Awaiting Principal Tier 2)"]
    S -->|Tier 1 Return| R1["Returned (Tier resets to 1)"]
    UR -->|TwoTier: Principal / AcademicHead Approves| A2["Approved (Final)"]
    UR -->|Tier 2 Return| R2["Returned (Tier resets to 1)"]
    R1 -->|Coordinator Resubmits| S
    R2 -->|Coordinator Resubmits| S
```

| Role | Single-Tier Review | Two-Tier: Tier 1 | Two-Tier: Tier 2 | `/settings` Policy Edit | Self-Approval / Self-Return |
| :--- | :---: | :---: | :---: | :---: | :---: |
| `Principal` | **Approve / Return** | Read-Only (`403` on act) | **Approve / Return** | **Yes** (own school) | **Blocked (`400`)** |
| `AcademicHead` | **Approve / Return** | Read-Only (`403` on act) | **Approve / Return** | No (`403`) | **Blocked (`400`)** |
| `SeniorCoordinator` | **Approve / Return** | **Approve / Return** (branch) | Read-Only (`403` on act) | No (`403`) | **Blocked (`400`)** |
| `HOD` | **Approve / Return** | **Approve / Return** (branch) | Read-Only (`403` on act) | No (`403`) | **Blocked (`400`)** |
| `SchoolAdmin` | **Approve / Return** | Read-Only (`403` on act) | Read-Only (`403` on act) | No (`403`) | **Blocked (`400`)** |
| `Owner` | **Approve / Return** | Read-Only (`403` on act) | **Approve / Return** (tenant) | **Yes** (own tenant) | **Blocked (`400`)** |
| `PlatformAdmin` | **Approve / Return** | Read-Only (`403` on act) | **Approve / Return** | **Yes** | **Blocked (`400`)** |
| `Coordinator` | Denied (`403`) | Denied (`403`) | Denied (`403`) | Denied (`403`) | Denied |
| `Teacher` | Denied (`403`) | Denied (`403`) | Denied (`403`) | Denied (`403`) | Denied |

---

## 4. Automated Verification Results

- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **Unit Tests**: **62 / 62 Passed** (`EduScope.UnitTests`, including 11 new `SchoolDateTimeAndRecurrenceTests`).
- **Integration Tests — Consecutive Run 1**: **197 / 197 Passed** (0 failed, 0 skipped, 51s).
- **Integration Tests — Consecutive Run 2**: **197 / 197 Passed** (0 failed, 0 skipped, 1m).
  - Includes 9 tests in `Phase61MultiTierApprovalIntegrationTests` and 4 comprehensive tests in `Phase61RoleSecurityAndMigrationTests` (covering all 9 roles + multi-role separation of duties, `/api/v1/schools/{id}/approval-policy`, 3-student partial batch, weekly recurrence independence, real parallel `Task.WhenAll` concurrency safety, and pre-Phase-6.1 schema upgrade + idempotent `MigrateAsync` verification).

---

## 5. Browser Verification Results (All Applicable Personas)

Executed via Puppeteer against disposable `EduScope_IT_P61_Browser` (subsequently dropped):
- `Principal` (`nadia@greenfield.edu.pk`): Single-Tier approval in `/reviews` drawer, `/settings` switch to `TwoTier`, Tier 1 hidden from `/reviews` and read-only on `/tasks/{id}`, Tier 2 return validation & final approval in drawer — **PASS**.
- `HOD` (`kamran@greenfield.edu.pk`): Sees Tier 1 item in `/reviews` — **PASS**.
- `SeniorCoordinator` (`farah@greenfield.edu.pk`): Approves Tier 1 in `/reviews` drawer — **PASS**.
- `Teacher` (`ayesha@greenfield.edu.pk`): Denied `/reviews` (`403`) and isolated from Tier 1 `UnderReview` on `/assessments` — **PASS**.
- `Coordinator` (`sana@greenfield.edu.pk`): Denied `/reviews` (`403`) and `/tasks` loaded — **PASS**.
- `SchoolAdmin` (`schooladmin.browser@greenfield.edu.pk`): Tier 2 excluded from `/reviews` — **PASS**.
- `PlatformAdmin` (`admin@eduscope.app`): `/reviews` loaded and sees Tier 2 item — **PASS**.
- **Responsive Drawer Checks (`320px`, `375px`, `390px`, `768px`, `1280px`)**: Zero horizontal overflow, badges, approval history, confirmation, and return validation verified — **PASS**.

---

## 6. Database Safety, Migration Validation & Rollback Plan

- **Protected & Preserved Databases**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` verified `ONLINE` and **strictly untouched**.
- **Idempotent Deployment SQL**: Generated and inspected [20261203190722_Phase6MultiTierApproval_Idempotent.sql](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/docs/migrations/20261203190722_Phase6MultiTierApproval_Idempotent.sql) (additive only: 1 column on `Schools`, 3 columns on `AssessmentInstances` with `DEFAULT 1`, new `AssessmentApprovalHistories` table + index; zero `DROP` statements).

### Safe Deployment & Rollback Procedure (Run Only After Product Owner Authorization)
1. **Backup**:
   ```powershell
   sqlcmd -S "Anjum-Mac" -E -Q "BACKUP DATABASE [EduScopeDb_New] TO DISK = 'C:\Backups\EduScopeDb_New_PrePhase61.bak' WITH INIT"
   ```
2. **Apply Migration**:
   ```powershell
   dotnet ef database update --project "src\EduScope.Infrastructure" --startup-project "src\EduScope.Api" --connection "Server=Anjum-Mac;Database=EduScopeDb_New;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
   ```
3. **Rollback (if ever needed)**:
   ```powershell
   dotnet ef database update 20261119045647_Phase5AssignmentPlansFix --project "src\EduScope.Infrastructure" --startup-project "src\EduScope.Api" --connection "Server=Anjum-Mac;Database=EduScopeDb_New;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
   ```
   *(Or restore `C:\Backups\EduScopeDb_New_PrePhase61.bak`.)*

---

## 7. Visual Studio 2026 Manual Testing Guide

Launch profile: **`EduScope - API + Web`** (`https://localhost:7055` API, `https://localhost:7172` Web) after migration authorization.
Demo accounts (password `Password123!`):
- Principal: `nadia@greenfield.edu.pk` | SeniorCoordinator: `farah@greenfield.edu.pk` | HOD: `kamran@greenfield.edu.pk` | Coordinator: `sana@greenfield.edu.pk` | Teacher: `ayesha@greenfield.edu.pk`

1. **Starting Mode**: Log in as Principal → `/settings` → confirm `SingleTier` is active.
2. **Single-Tier Baseline**: Assign a Teacher assessment to `sana`, submit as `sana`, approve in `/reviews` as `nadia` → status `Approved`.
3. **Switch to Two-Tier**: As `nadia`, open `/settings`, select `TwoTier`, click **Save Approval Policy**.
4. **Tier 1 Review**: Create & submit a new Teacher assessment as `sana`. Log in as `nadia` → confirm it is **not** in `/reviews` actionable queue. Log in as `farah` (or `kamran`) → `/reviews` shows `Awaiting Tier 1 Review` (`Tier 1 of 2`). Click **Review Assessment →** → **Approve Tier 1 →**.
5. **Tier 2 Return & History**: Log in as `nadia` → `/reviews` shows `Awaiting Principal Approval` (`Tier 2 of 2`). Open drawer → verify **Approval History** lists Tier 1 decision. Click **Return for Correction** with a reason → status `Returned`.
6. **Resubmission Restart**: Log in as `sana` → `/tasks` (`Action Needed`) → revise and resubmit → verify it restarts at Tier 1 (`farah`), not Tier 2 (`nadia`). Complete Tier 1 → Tier 2 approval and verify all 3 history entries appear chronologically.
7. **Batch Independence**: Create a Student batch assignment, submit 2+ students, Tier 1 approve Student 1 and return Student 2 → verify independent progression.
8. **Policy Snapshot & Restore**: With an assessment submitted under `TwoTier`, switch `/settings` back to `SingleTier`. Verify the in-progress assessment still requires Tier 1 + Tier 2, while newly submitted assessments use `SingleTier`. Leave `/settings` on `SingleTier` when finished.
