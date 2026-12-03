# EduScope — Phase 6.1 (TSK-601) Completion Report: Review & Multi-Tier Approval Workflow

**Status**: **TSK-601 Implemented and Automatically Verified — Awaiting Migration Authorization and Product Owner Manual Acceptance.**
**Branch**: `feature/phase-6-1-multi-tier-approval` (branched from verified `origin/main` `0456e171140122603585131fbaf2d796bce7b95d`)
**Date**: 2026-12-04

---

## 1. Executive Summary & Product Owner Decisions Preserved

Phase 6.1 extends the existing Phase 5 / Phase 5.5.4 supervisory review engine with **optional school-level Two-Tier Approval** (`SingleTier` default preserved), **Approval Policy Snapshots**, and an **append-only `AssessmentApprovalHistory` audit trail**, without rebuilding the `/reviews` queue, slide-over Principal Review Drawer, or Coordinator assessment execution.

### Documented Product Owner Decisions (for TSK-601, TSK-602, TSK-603)
1. **Approval Mode**: `SingleTier` remains the default. Optional `TwoTier` approval may be enabled at the school level.
2. **Observation Release (TSK-602)**: Auto-Release on Final Approval is the default. Manual Release may be enabled at the school level. Preserve existing teacher observation visibility behavior for eligible historical approved records.
3. **Teacher Observations (TSK-602)**: Teacher `/observations` includes only teacher-targeted observations. Student batch assessments are excluded from this module.
4. **Corrective Actions (TSK-603)**: An authorized Coordinator may verify and close a Teacher's action if appropriately scoped and not assigned to that Coordinator. An action assignee cannot verify and close their own work.

---

## 2. Exact Files Changed

### Domain & Persistence
- `src/EduScope.Domain/Enums/DomainEnums.cs` — Added `ApprovalMode` (`SingleTier = 1`, `TwoTier = 2`) and `ApprovalDecision` (`Approved = 1`, `Returned = 2`).
- `src/EduScope.Domain/Entities/Tenancy/TenancyEntities.cs` — Added `School.ApprovalMode` (default `ApprovalMode.SingleTier`).
- `src/EduScope.Domain/Entities/Assessments/AssessmentEntities.cs` — Added `ApprovalPolicySnapshot`, `RequiredApprovalTiers`, `CurrentApprovalTier`, and `ApprovalHistory` collection on `AssessmentInstance`; added `AssessmentApprovalHistory` entity.
- `src/EduScope.Infrastructure/Persistence/EduScopeDbContext.cs` — Added `AssessmentApprovalHistories` `DbSet` and EF Core configuration/defaults/indexes.
- `src/EduScope.Infrastructure/Migrations/20261203190722_Phase6MultiTierApproval.cs` (+ Designer & ModelSnapshot) — EF Core Code First migration.

### Contracts & Application Interfaces
- `src/EduScope.Contracts/Tenancy/SchoolBranchContracts.cs` — Added `ApprovalMode` to `SchoolDto` and `UpdateSchoolApprovalPolicyRequest`.
- `src/EduScope.Contracts/Tasks/TaskContracts.cs` — Added `AssessmentApprovalHistoryDto` and tier/snapshot/label/history fields to `AssessmentInstanceDto`, `PendingReviewDto`, and `ReviewDetailDto`.
- `src/EduScope.Application/Interfaces/ISchoolBranchService.cs` — Added `UpdateSchoolApprovalPolicyAsync`.

### Infrastructure Services
- `src/EduScope.Infrastructure/Services/SchoolBranchService.cs` — Implemented `UpdateSchoolApprovalPolicyAsync` and `SchoolDto.ApprovalMode` mapping.
- `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs` — Captured `ApprovalPolicySnapshot` & `RequiredApprovalTiers` on initial submission, reset `CurrentApprovalTier = 1` on submission/resubmission, preserved snapshot across returns, updated `TaskOccurrence` aggregation for `UnderReview`, and excluded `UnderReview` from batch resubmit.
- `src/EduScope.Infrastructure/Services/AssessmentReviewService.cs` — Implemented tier-aware queue filtering (`GetPendingReviewsAsync`), `CanActOnCurrentTier` enforcement, Tier 1 → Tier 2 progression (`UnderReview`), Tier 2 final approval (`Approved`), Return tier reset, append-only `AssessmentApprovalHistory` persistence, and `DbUpdateConcurrencyException` protection.
- `src/EduScope.Infrastructure/Services/DashboardService.cs` — Scoped Principal/Tier-1 pending review counts to actionable tier items while keeping `ApprovedAssessmentsCount` strictly on `AssessmentStatus.Approved`.

### API & Web UI
- `src/EduScope.Api/Controllers/v1/SchoolsController.cs` — Added `PUT /api/v1/schools/{id:guid}/approval-policy`.
- `src/EduScope.Web/Services/IEduScopeApiClient.cs` & `EduScopeApiClient.cs` — Added `UpdateSchoolApprovalPolicyAsync`.
- `src/EduScope.Web/Controllers/ReviewsController.cs` — Differentiated Tier 1 vs Final approval success messages.
- `src/EduScope.Web/Controllers/SettingsController.cs` & `src/EduScope.Web/Views/Settings/Index.cshtml` — Wired school-level Approval Policy (`SingleTier` / `TwoTier`) persistence.
- `src/EduScope.Web/Views/Reviews/Index.cshtml` — Displayed tier status labels (`Awaiting Tier 1 Review`, `Awaiting Principal Approval`), `Tier X of 2` badges, dynamic `Approve Tier 1 →` button label, and chronological **Approval History** section inside the Review Drawer.

### Automated Tests
- `tests/EduScope.IntegrationTests/Phase61MultiTierApprovalIntegrationTests.cs` — Added 9 integration test methods covering all 16 required regression scenarios.

---

## 3. Schema Changes

1. **`Schools` table**:
   - `ApprovalMode` (`int`, non-null, default `1` = `SingleTier`).
2. **`AssessmentInstances` table**:
   - `ApprovalPolicySnapshot` (`int`, non-null, default `1` = `SingleTier`).
   - `RequiredApprovalTiers` (`int`, non-null, default `1`).
   - `CurrentApprovalTier` (`int`, non-null, default `1`).
3. **`AssessmentApprovalHistories` table** (new):
   - `Id` (`uniqueidentifier` PK), `TenantId` (`uniqueidentifier`), `AssessmentInstanceId` (`uniqueidentifier` FK → `AssessmentInstances.Id` Cascade), `ApprovalTier` (`int`), `ReviewerUserId` (`uniqueidentifier`), `ReviewerName` (`nvarchar(200)`), `ReviewerRole` (`nvarchar(100)`), `Decision` (`int`), `Remarks` (`nvarchar(max)` nullable), `PreviousStatus` (`int`), `NextStatus` (`int`), `PreviousTier` (`int`), `NextTier` (`int`), `DecidedAtUtc` (`datetime2`).
   - Composite index: `IX_AssessmentApprovalHistories_AssessmentInstanceId_DecidedAtUtc`.

---

## 4. Approval Flow Diagrams

```mermaid
flowchart LR
    D[Draft / Returned] -->|Coordinator Submits| S["Submitted (Tier 1)"]
    S -->|SingleTier Policy| A1["Approved (Final)"]
    S -->|TwoTier: SeniorCoord / HOD Approves| UR["UnderReview (Awaiting Principal Tier 2)"]
    S -->|Tier 1 Return| R1["Returned (Tier resets to 1)"]
    UR -->|TwoTier: Principal Approves| A2["Approved (Final)"]
    UR -->|Tier 2 Return| R2["Returned (Tier resets to 1)"]
    R1 -->|Coordinator Resubmits| S
    R2 -->|Coordinator Resubmits| S
```

---

## 5. Role Permissions & Approval History Model

| Policy Mode | Tier | Actionable Roles | Non-Actionable Supervisors (Read-Only Inspect) |
| :--- | :--- | :--- | :--- |
| `SingleTier` (Default) | Tier 1 of 1 | `Principal`, `AcademicHead`, `SeniorCoordinator`, `HOD`, `SchoolAdmin`, `Owner`, `PlatformAdmin` | — |
| `TwoTier` | Tier 1 of 2 | `SeniorCoordinator`, `HOD` (Branch-scoped), `Owner`, `PlatformAdmin` | `Principal`, `AcademicHead` (cannot skip Tier 1) |
| `TwoTier` | Tier 2 of 2 | `Principal`, `AcademicHead` (School-scoped), `Owner`, `PlatformAdmin` | `SeniorCoordinator`, `HOD` (cannot approve Tier 2) |

- **No Self-Approval / No Self-Return**: `EvaluatorUserId != ReviewerUserId` enforced on all tiers (except `PlatformAdmin`).
- **Multi-Role Guard**: Holding both `Principal` and `SeniorCoordinator` cannot skip Tier 1; Tier 1 approval always advances `CurrentApprovalTier` to `2` (`UnderReview`) and never finalizes.
- **Approval History**: Every `Approved` or `Returned` decision appends an immutable `AssessmentApprovalHistory` row; prior cycles are never overwritten.

---

## 6. Automated & Browser Verification

- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **Unit Tests**: `51 / 51 Passed` (`EduScope.UnitTests`).
- **Phase 6.1 Integration Tests**: `9 / 9 Passed` in `Phase61MultiTierApprovalIntegrationTests` (covering Scenarios 01–16 against disposable `EduScope_IT_*` SQL Server DB).
- **Full Integration Run**: `182 / 193 Passed`. Note: All 11 failures were in pre-existing `Phase5AssignmentAndExecutionIntegrationTests` because the test run occurred between `00:00` and `05:00` PKT (`UTC` `19:17`, where `DateTime.UtcNow.Date` is 1 calendar day behind `Pakistan Standard Time` and triggers the Phase 5.5.2 past-date guard). Zero Phase 6.1 regressions occurred.
- **Puppeteer Browser Verification** (against disposable `EduScope_IT_P61_Browser`, dropped cleanly afterward):
  - Single-Tier Principal approval in `/reviews` drawer: **PASS**.
  - Switching `/settings` to `TwoTier`: **PASS**.
  - Tier 1 SeniorCoordinator approval (`Awaiting Tier 1 Review`, `Tier 1 of 2`): **PASS**.
  - Tier 2 Principal return + `Approval History` visibility (`Awaiting Principal Approval`, `Tier 2 of 2`): **PASS**.
  - Coordinator resubmission → Tier 1 → Tier 2 final approval: **PASS**.
  - Responsive drawer checks across `320px`, `375px`, `390px`, `768px`, and `1280px` with zero horizontal overflow: **PASS**.

---

## 7. Database Safety & Migration Deployment Instructions

- **Protected Databases**: `EduScopeDb` and `EduScopeDb_New` were **strictly untouched**.
- **Current State**: Migration `20261203190722_Phase6MultiTierApproval` is generated and verified on disposable `EduScope_IT_*` databases, **awaiting explicit Product Owner authorization** before applying to `EduScopeDb_New`.

### Safe Migration Procedure (Run Only After Product Owner Authorization)
1. Back up `EduScopeDb_New` before applying schema changes:
   ```powershell
   sqlcmd -S "Anjum-Mac" -E -Q "BACKUP DATABASE [EduScopeDb_New] TO DISK = 'C:\Backups\EduScopeDb_New_PrePhase61.bak' WITH INIT"
   ```
2. Apply the migration to `EduScopeDb_New`:
   ```powershell
   dotnet ef database update --project "src\EduScope.Infrastructure" --startup-project "src\EduScope.Api" --connection "Server=Anjum-Mac;Database=EduScopeDb_New;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
   ```
3. Launch Visual Studio 2026 profile `EduScope - API + Web` (`https://localhost:7055` API, `https://localhost:7172` Web).

---

## 8. Known Limitations

- Pre-existing `Phase5AssignmentAndExecutionIntegrationTests` that pass `DateTime.UtcNow.Date` as `StartDate` fail the Phase 5.5.2 past-date guard when executed between `00:00` and `05:00` PKT.
- `PRINT-DEBT-01` through `PRINT-DEBT-04` and `UX-DEBT-01` remain deferred per Product Owner scope.

---

## 9. Manual Test Checklist (For Product Owner After Migration Authorization)

1. **MT-61-01 (Single-Tier Default)**: Log in as Principal (`nadia@greenfield.edu.pk`), verify `/settings` shows `SingleTier` by default. Submit an assessment as Coordinator (`sana@greenfield.edu.pk`) and approve in `/reviews` drawer in one click. Verify status becomes `Approved`.
2. **MT-61-02 (Enable Two-Tier)**: In `/settings`, switch Approval Policy to `TwoTier` and click **Save Approval Policy**.
3. **MT-61-03 (Tier 1 Queue Isolation)**: Submit a new assessment as Coordinator (`sana@greenfield.edu.pk`). Log in as Principal (`nadia@greenfield.edu.pk`) → confirm the new submission is **not** actionable in `/reviews`. Log in as SeniorCoordinator (`farah@greenfield.edu.pk`) → confirm it shows `Awaiting Tier 1 Review` and `Tier 1 of 2`.
4. **MT-61-04 (Tier 1 Approve → Tier 2)**: As SeniorCoordinator, open drawer, click **Approve Tier 1 →**, add remarks, confirm. Verify it leaves Tier 1 queue and is NOT marked `Approved` on Dashboard or Teacher view.
5. **MT-61-05 (Tier 2 Return & History)**: Log in as Principal (`nadia@greenfield.edu.pk`), open `/reviews`, verify item shows `Awaiting Principal Approval` (`Tier 2 of 2`) and drawer **Approval History** lists Tier 1 approval. Click **Return for Correction** with a reason.
6. **MT-61-06 (Resubmit Restarts at Tier 1)**: As Coordinator (`sana@greenfield.edu.pk`), revise and resubmit. Verify it goes back to Tier 1 (`farah@greenfield.edu.pk`), NOT directly to Principal. Complete Tier 1 → Tier 2 approval and verify all 3 history entries appear chronologically.
7. **MT-61-07 (Student Batch Independence)**: In `TwoTier` mode, submit 2 students in a batch; Tier 1 approve Student 1 and return Student 2; verify Student 1 moves to Tier 2 while Student 2 returns independently.
8. **MT-61-08 (Policy Snapshot)**: With an assessment in-progress under `TwoTier`, switch `/settings` back to `SingleTier`. Verify the in-progress assessment still completes its `TwoTier` chain while newly submitted assessments use `SingleTier`.
