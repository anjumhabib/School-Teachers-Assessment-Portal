# EduScope — Phase 6.2 (TSK-602) Completion Report: Observation Release, Teacher Visibility, Acknowledgement & Feedback

**Status**: **Done — Formally Accepted by Product Owner on December 6, 2026.**  
**Branch**: `feature/phase-6-2-observation-release-feedback` (branched from verified `origin/main` `579a5c97c099f7f19143de5726fbd709b298170b`)  
**Date**: 2026-12-05  
**Scope Guard**: `TSK-603` (Corrective Actions Tracker) has **not** been started.

---

## 1. Implemented Architecture

Phase 6.2 implements an end-to-end, policy-driven observation release and teacher acknowledgement workflow across all Clean Architecture layers:

```mermaid
flowchart LR
    S["Submitted / UnderReview"] -->|SingleTier or TwoTier Tier 2 Final Approval| A["Approved"]
    A -->|AutoOnApproval| R["Released (IsReleased=true)"]
    A -->|ManualRelease| W["Awaiting Release (IsReleased=false)"]
    W -->|Supervisor: Release to Teacher| R
    R -->|Teacher Views Feedback| ACK["Acknowledged + Optional Reflection"]
```

- **Independent Lifecycle Separation**: `AssessmentInstance.Status` remains `Approved` after release and after teacher acknowledgement. Release (`IsReleased`, `ReleasedAtUtc`, `ReleasedByUserId`, `ReleasePolicySnapshot`) and acknowledgement (`AcknowledgedAtUtc`, `AcknowledgedByUserId`, `TeacherReflectionNotes`) are modeled independently of approval status and approval history.
- **No Duplicate Rubric Engine**: `/observations/{id}` reuses `TaskCriterionTreeMapper.BuildCriteriaTree` and `~/Views/Tasks/_TaskCriterionItem.cshtml` with `ViewData["IsReadOnly"] = true` and authoritative server-calculated scores.

---

## 2. Schema Changes & Migration

- **Enum (`EduScope.Domain/Enums/DomainEnums.cs`)**: Added `ObservationReleaseMode` (`AutoOnApproval = 1`, `ManualRelease = 2`).
- **`School` (`EduScope.Domain/Entities/Tenancy/TenancyEntities.cs`)**: Added `ObservationReleaseMode` (default `AutoOnApproval`).
- **`AssessmentInstance` (`EduScope.Domain/Entities/Assessments/AssessmentEntities.cs`)**: Added:
  - `IsReleased` (`bit`, default `false`)
  - `ReleasedAtUtc` (`datetime2`, nullable)
  - `ReleasedByUserId` (`uniqueidentifier`, nullable)
  - `ReleasePolicySnapshot` (`int`, nullable)
  - `AcknowledgedAtUtc` (`datetime2`, nullable)
  - `AcknowledgedByUserId` (`uniqueidentifier`, nullable)
  - `TeacherReflectionNotes` (`nvarchar(2000)`, nullable)
  - Composite index `IX_AssessmentInstances_TenantId_TargetType_Status_IsReleased_TargetId`
- **EF Core Migration**: `src/EduScope.Infrastructure/Migrations/20261205085216_Phase62ObservationReleaseAndFeedback.cs`
- **Idempotent Deployment SQL**: [20261205085216_Phase62ObservationReleaseAndFeedback_Idempotent.sql](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/docs/migrations/20261205085216_Phase62ObservationReleaseAndFeedback_Idempotent.sql)

---

## 3. Release Policy Rules & Historical Compatibility

1. **Default Policy**: `AutoOnApproval`. When final approval completes in `AssessmentReviewService.ApproveAssessmentAsync` (Single-Tier, or Two-Tier Tier 2 only — never Tier 1), `IsReleased` is set to `true` transactionally with `ReleasedAtUtc` and `ReleasedByUserId`.
2. **Manual Policy**: `ManualRelease`. On final approval, `IsReleased` remains `false` (`ReleasePolicySnapshot = ManualRelease`) until an authorized academic supervisor explicitly invokes **Release to Teacher**.
3. **Policy Change Isolation**: The school's `ObservationReleaseMode` is evaluated at final approval time (`ReleasePolicySnapshot` is recorded). Changing the school policy later does **not** retroactively release or hide already processed observations.
4. **Historical Compatibility**: During migration `20261205085216_Phase62ObservationReleaseAndFeedback`, a deterministic SQL rule sets `IsReleased = 1` for pre-existing `Approved` (`Status = 4`) `Teacher` (`TargetType = 1`) instances while keeping `ReleasedAtUtc` and `ReleasedByUserId` as `NULL` (never fabricating historical actors or timestamps). Historical unapproved assessments (`Draft`, `Submitted`, `UnderReview`, `Returned`) and student assessments (`TargetType = 2`) remain `IsReleased = 0`.

---

## 4. All-Role Authorization Matrix & Teacher Visibility Security

| Role | `/observations` List | `GET /api/v1/observations/{id}` | `/awaiting-release` | `POST /release` | `POST /acknowledge` | `/settings` Release Policy |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Teacher** | Own released teacher observations only | Own released only (`404` otherwise) | `403 Forbidden` | `403 Forbidden` | Own released only (`403` on others) | `403 Forbidden` |
| **Coordinator** | Empty (unless also Teacher) | `404` (unless also target Teacher) | `403 Forbidden` | `403 Forbidden` | `403 Forbidden` | `403 Forbidden` |
| **SeniorCoordinator / HOD / HeadOfDepartment** | Supervisory view (branch) | Scoped teacher observations | Scoped (`200 OK`) | **Allowed** (branch, ManualRelease) | `403` (unless target Teacher) | `403 Forbidden` |
| **Principal / VicePrincipal / AcademicHead** | Supervisory view (school) | Scoped teacher observations | Scoped (`200 OK`) | **Allowed** (school, ManualRelease) | `403` (unless target Teacher) | **Allowed** (own school) |
| **SchoolAdmin / Owner** | Read-only oversight | Scoped read-only | Read-only (`200 OK`) | `403 Forbidden` | `403 Forbidden` | Owner: **Allowed**; SchoolAdmin: `403` |
| **PlatformAdmin** | Read-only oversight (with explicit context) | Scoped read-only | Read-only (`200 OK`) | `403 Forbidden` | `403 Forbidden` | **Allowed** |

- **Defense-in-Depth**: `AssessmentExecutionService` (`GetTaskByIdAsync`, `GetTaskDetailsAsync`, `GetAssessmentInstanceAsync`, `GetAssessmentsListAsync`) was also hardened so Teachers cannot bypass `ManualRelease` via `/api/v1/assessments` or `/api/v1/tasks`.
- **Student Batch Exclusion**: `TargetType == AssessmentTargetType.Student` is excluded from all `/observations` queries and rejected (`400 BadRequest`) on `POST /api/v1/observations/{id}/release`.

---

## 5. Acknowledgement Behavior

- Exact UI confirmation wording: **"I confirm that I have read this observation and its feedback."**
- Optional field: **"My Reflection (Optional)"** (max 2000 characters, validated server-side and client-side, safely HTML-encoded on render with newline preservation).
- Help text: **"You may share your comments or planned improvements. Acknowledging does not mean you agree with every finding."**
- Idempotent & Immutable: Repeated or concurrent `POST /acknowledge` requests do not overwrite `AcknowledgedAtUtc`, `AcknowledgedByUserId`, or `TeacherReflectionNotes`, and never create duplicate `AuditLog` entries.
- Scores, responses, approval decisions, and approval history are never modified by acknowledgement.

---

## 6. Automated, Browser & Migration Verification

- **Debug & Release Builds**: `dotnet build EduScope.slnx --configuration Debug` & `Release` — **0 Warnings, 0 Errors**.
- **Unit Tests**: **67 / 67 Passed** (`Phase62ObservationReleaseUnitTests.cs`: 5 tests + 62 baseline).
- **Integration Tests — Consecutive Run 1**: **234 / 234 Passed** (`0 Failed, 0 Skipped`, `1m 9s`).
- **Integration Tests — Consecutive Run 2**: **234 / 234 Passed** (`0 Failed, 0 Skipped`, `1m 19s`).
  - Covers `Phase62ObservationReleaseIntegrationTests.cs` (Scenarios A–K: SingleTier AutoRelease, TwoTier AutoRelease + Return/Resubmission, ManualRelease + idempotency, 3-Teacher + cross-tenant/branch/forged-GUID isolation, Student batch exclusion, pre-Phase-6.2 historical SQL upgrade + idempotent `MigrateAsync`, `Task.WhenAll` concurrency, policy change isolation, qualitative/multiline/length/idempotency edge cases, and all-role matrix) and `Phase62ObservationsWebTests.cs` (13 Web MVC & navigation tests).
- **Real Browser & Responsive Viewport Verification**: Executed via Puppeteer against live `EduScope.Api` + `EduScope.Web` backed by disposable `EduScope_IT_P62_Browser`:
  - Principal `/settings` switch to `ManualRelease` — **PASS**.
  - Principal `/reviews` drawer approval — **PASS**.
  - Teacher `/observations` isolation while unreleased — **PASS**.
  - Principal `/observations?tab=awaiting_release` **Release to Teacher** — **PASS**.
  - Teacher `/observations` & `/observations/{id}` feedback view, confirmation, multiline reflection, refresh persistence — **PASS**.
  - Principal `/observations?tab=acknowledged` reflection indicator — **PASS**.
  - Responsive zero horizontal overflow across `320px`, `375px`, `390px`, `768px`, and `1280px` — **PASS**.

---

## 7. Protected Databases & Safe Deployment Instructions

- **Protected Databases & Authorized `EduScopeDb_New` Migration**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` are `ONLINE` and strictly untouched by automated tests. Under explicit Product Owner authorization, migration `20261205085216_Phase62ObservationReleaseAndFeedback` was applied cleanly to `ANJUM-MAC / EduScopeDb_New` after taking verified backup `EduScopeDb_New_PrePhase62_20261205_154727.bak` (`RESTORE VERIFYONLY WITH CHECKSUM` valid), marking 16 historical approved teacher observations `IsReleased = 1` with `NULL` release timestamps/actors and preserving all pre-migration row counts.
- **Safe Deployment Steps (Only After Explicit Product Owner Authorization)**:
  1. Confirm exact target database (`ANJUM-MAC / EduScopeDb_New`).
  2. Take a full SQL Server backup (`BACKUP DATABASE [EduScopeDb_New] TO DISK = '...' WITH INIT, CHECKSUM;`) and verify with `RESTORE VERIFYONLY`.
  3. Apply `docs/migrations/20261205085216_Phase62ObservationReleaseAndFeedback_Idempotent.sql` (or `dotnet ef database update` with explicit PO authorization).
  4. Validate `__EFMigrationsHistory` contains `20261205085216_Phase62ObservationReleaseAndFeedback` and historical approved teacher observations have `IsReleased = 1` with `ReleasedAtUtc IS NULL`.

---

## 8. Visual Studio 2026 Manual Testing Guide

Launch profile: **`EduScope - API + Web`** (`https://localhost:7055` API, `https://localhost:7172` Web) **after** Product Owner migration authorization.  
Demo accounts (password `Password123!`):
- Principal: `nadia@greenfield.edu.pk` | SeniorCoordinator: `farah@greenfield.edu.pk` | Coordinator: `sana@greenfield.edu.pk` | Teacher: `ayesha@greenfield.edu.pk`

1. **AutoOnApproval Baseline**: Confirm `/settings` shows `AutoOnApproval` (default). Assign a Teacher observation to `sana`, submit as `sana`, approve as `nadia` → log in as `ayesha` → `/observations` shows **New Feedback**. Click **View Feedback** → check confirmation box, add optional reflection, click **Acknowledge Observation**, refresh page → confirm **Acknowledged** persists.
2. **ManualRelease Flow**: As `nadia`, open `/settings`, switch Observation Release Policy to `ManualRelease`, click **Save Release Policy**. Create, submit, and approve a new Teacher observation. Log in as `ayesha` → confirm it is **not** visible. Log in as `nadia` → `/observations` (**Awaiting Release**) → click **Release to Teacher**. Log in as `ayesha` → confirm it now appears and can be acknowledged.
3. **Two-Tier Release Gate**: With `TwoTier` approval enabled, confirm Tier 1 approval by `farah` does **not** release the observation to `ayesha`; only Tier 2 approval by `nadia` releases it (or queues it under Awaiting Release if `ManualRelease`).
4. **Student Batch Exclusion**: Approve a Student batch assessment → confirm it does **not** appear in `/observations` for teachers or supervisors.
5. **Restore Default**: Reset `/settings` back to `SingleTier` and `AutoOnApproval` when finished.

---

## 9. Known Limitations / Deferred Items

- **Deferred Items**:
  - `STAFF-DEBT-01` (High Priority, Phase 6.2): Staff Management UI (`/staff`) self-service account editing (edit user details, change Account Role, safe user deactivation without hard-delete, Identity-backed password reset, and auth-claim invalidation).
  - Pre-existing `PRINT-DEBT-01..04` (Phase 5.5.5) and `UX-DEBT-01` (Phase 5.5.2) remain tracked in `TASKS.md` / `PROGRESS.md`.
