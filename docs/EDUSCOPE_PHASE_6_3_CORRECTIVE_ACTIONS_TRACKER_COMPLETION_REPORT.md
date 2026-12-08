# EduScope — Phase 6.3 (TSK-603): Corrective Actions Tracker Completion Report

**Task:** `TSK-603` — Corrective Actions Tracker  
**Branch:** `feature/phase-6-3-corrective-actions-tracker`  
**Base Main Commit:** `5985a40434efb377c263049b1d34c0489697cdfe`  
**Status:** **Done — Formally Accepted by Product Owner (December 8, 2026)**  
**Date:** December 8, 2026  

---

## 1. Executive Summary

Phase 6.3 (`TSK-603`) implements the end-to-end **Corrective Actions Tracker** across Domain, EF Core, Application/Infrastructure services, versioned REST API (`/api/v1/corrective-actions/*`), and MVC Razor UI (`/corrective-actions`, `/corrective-actions/{id}`), integrated with Phase 6.1/6.2 approved assessments and teacher observation release privacy.

---

## 2. Domain Model & Database Changes

- **Extended `CorrectiveAction`** (`src/EduScope.Domain/Entities/Quality/QualityEntities.cs`):
  - Added `AssessmentInstanceId` (nullable FK to `AssessmentInstance`), `CriterionId` (nullable FK to `TemplateCriterion`), `ExpectedOutcome`, `SubmittedForVerificationAtUtc`, `VerifiedAtUtc`, `VerifiedByUserId`, `VerifiedByName`, `ClosureRemarks`, `LastReturnReason`, `WasClosedLate`, and `RowVersion` (`rowversion` concurrency token).
- **Extended `ActionStatus` & Added `CorrectiveActionUpdateType`** (`src/EduScope.Domain/Enums/DomainEnums.cs`):
  - Preserved legacy values `Open = 1`, `InProgress = 2`, `UnderReview = 3` (UI: *Awaiting Verification*), `Resolved = 4`, `Closed = 5`, and added `ReturnedForWork = 6` and `Cancelled = 7`.
- **New Append-Only Entities**:
  - `CorrectiveActionUpdate` (`CorrectiveActionUpdates` table): progress notes, evidence references (`EvidenceFileId`, `EvidenceFileName`), author metadata, and UTC timestamps.
  - `CorrectiveActionHistory` (`CorrectiveActionHistories` table): lifecycle transition audit trail (`Created`, `Reassigned`, `Started`, `ProgressUpdated`, `SubmittedForVerification`, `ReturnedForWork`, `VerifiedAndClosed`, `Reopened`, `Cancelled`, `DetailsUpdated`).
- **EF Core Migration & Idempotent SQL**:
  - Migration: `20261206170811_Phase63CorrectiveActionsTracker`
  - Idempotent SQL Script: `docs/migrations/20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql`

---

## 3. Workflow State Machine

| Transition | Trigger / Endpoint | Rules Enforced |
|---|---|---|
| `Open` / `ReturnedForWork` → `InProgress` | `POST /start` (or assignee `POST /updates` from `Open`) | Assignee only; idempotent if already `InProgress`. |
| `Open` / `InProgress` / `ReturnedForWork` → `UnderReview` | `POST /submit` | Assignee only; optional notes & evidence attachment. |
| `UnderReview` → `Closed` | `POST /verify` | Authorized supervisor only; **no self-verification**; computes `WasClosedLate` in school-local timezone. |
| `UnderReview` → `ReturnedForWork` | `POST /return` | Authorized supervisor only; **mandatory reason**; no self-return. |
| `Closed` / `Resolved` → `InProgress` | `POST /reopen` | Authorized supervisor only; **mandatory reason**; preserves all prior history. |
| `Open` / `InProgress` / `ReturnedForWork` / `UnderReview` → `Cancelled` | `POST /cancel` | Authorized supervisor only; **mandatory reason**. |

---

## 4. Role Authorization Matrix

- **Teacher**: Views only own assigned actions; hidden if linked to an unreleased `Teacher` observation (`IsReleased == false`); can start, post updates, attach evidence, and submit for verification; `403` on create/verify/return/reopen/cancel/assign.
- **Coordinator**: Views and works on own assigned actions; cannot self-verify or create/close other staff actions (`403`).
- **Principal / AcademicHead**: School-scoped create, edit, assign/reassign, verify/close (except self-assigned), return, reopen, cancel.
- **SeniorCoordinator / HOD**: Branch-scoped create, edit, assign/reassign, verify/close (except self-assigned), return, reopen, cancel.
- **Owner / SchoolAdmin / PlatformAdmin**: Read-only oversight (`403` on mutations).

---

## 5. Teacher Privacy, Student Assessments, Evidence & Audit

- **Teacher Observation Release Isolation**: Under `ManualRelease`, if a corrective action is linked to an `Approved` teacher observation with `IsReleased == false`, the target teacher cannot see it in `GET /api/v1/corrective-actions`, `GET /my`, KPI counts, or `GET /{id}` (`404 Not Found`) until the parent observation is released.
- **Student Assessments**: Actions linked to an approved `Student` `AssessmentInstance` reference the exact `AssessmentInstanceId` and never enter the teacher observation release workflow.
- **Evidence Handling**: Reuses `IFileStorageService` (private `App_Data/uploads/{tenantId}/` storage, 10MB limit, MIME allowlist). Downloads are served through `GET /api/v1/corrective-actions/{id}/evidence/{fileId}` and `/corrective-actions/{id}/evidence/{fileId}`, enforcing both action visibility and attachment linkage.
- **Audit Trail**: All create, update, assign, start, progress, submit, verify, return, reopen, and cancel operations write both `CorrectiveActionHistory` and `AuditLog` entries.

---

## 6. Verification Results

- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` — **0 Warnings, 0 Errors**.
- **Release Build**: `dotnet build EduScope.slnx --configuration Release` — **0 Warnings, 0 Errors**.
- **Unit Tests**: **70/70 Passed** (`Phase63CorrectiveActionsUnitTests` + all existing unit tests).
- **Integration Tests (Run 1)**: **247/247 Passed** (0 Failed, 0 Skipped, 1m 28s).
- **Integration Tests (Run 2)**: **247/247 Passed** (0 Failed, 0 Skipped, 1m 24s).
- **Headless Chrome CDP Browser Verification**: **14/14 Checks Passed** against disposable `EduScope_IT_P63_Browser` (dropped after test):
  - Principal board, Create Action, Teacher My Improvement Actions, Start Work, Progress Update, Submit for Verification, Principal Return for More Work, Teacher Resubmit, Principal Verify & Close, Teacher Bilal Privacy Isolation (404), and Responsive Viewports (`320px`, `375px`, `768px`, `1280px` with 0 horizontal overflow).
- **Protected Databases (Automated Tests):** `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain **strictly untouched** by automated tests.

---

## 7. Migration Deployment Record (Completed on `EduScopeDb_New`)

- Migration `20261206170811_Phase63CorrectiveActionsTracker` was **already applied** to `ANJUM-MAC / EduScopeDb_New` using [20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql](file:///c:/MyProjects/MyApps/School%20Assessment%20Portal/School%20Assessment%20App/docs/migrations/20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql) following verified `CHECKSUM` backup `EduScopeDb_New_PrePhase63_20261206_224951.bak`.
- Do **not** re-apply this migration to `EduScopeDb_New`. `EduScopeDb` and `EduScope_IT_20261130_074913_77806c05` remain untouched.

---

## 8. Product Owner Manual Test Checklist

1. **Create Action from Approved Observation**: Log in as Principal Nadia (`nadia@greenfield.edu.pk`), open an approved observation (`/observations/{id}`), click **Create Improvement Action**, assign to Ayesha Malik with High priority and future due date, and verify creation.
2. **Teacher Workflow & Evidence**: Log in as Teacher Ayesha (`ayesha@greenfield.edu.pk`), open **My Improvement Actions** (`/corrective-actions`), click **Start Work**, post a progress update with an attachment, and click **Submit for Verification**.
3. **Return & Resubmit**: As Nadia, click **Return for More Work** with a reason; verify Ayesha sees the return banner and resubmits.
4. **Verify & Close + History**: As Nadia, click **Verify & Close**; verify status becomes **Completed** and the full timeline is preserved.
5. **Privacy Check**: Log in as Teacher Bilal (`bilal@greenfield.edu.pk`) and confirm Ayesha's action is neither listed nor accessible by direct URL.
6. **Unreleased Observation Privacy**: Switch school release policy to `ManualRelease`, approve an observation without releasing it, create an action for the teacher, and confirm the teacher cannot see it until released.

---

## 9. Acceptance Hotfix Addendum (`P63-01` through `P63-05`) — December 8, 2026

- **P63-01 (Submitted-Work & Evidence Locking)**: Assignee `AddUpdateAsync` and `SubmitForVerificationAsync` reject `UnderReview` with `409 Conflict`; `Details.cshtml` displays a lock banner and hides progress/submit forms until returned or reopened. Derived `SubmissionAttemptNumber` tags each attempt's updates.
- **P63-02 (Supervisor Comments Separation)**: Added `CorrectiveActionUpdateType.SupervisorComment = 10` (schema-free). Non-assignee in-scope supervisors post `Supervisor Comment` / `Review Comment` without altering status or attaching/replacing assignee evidence.
- **P63-03 (Self-Management & Self-Verification Separation)**: Blocked self-assigned supervisors from `Update`, `Assign`, `Cancel`, `Reopen`, `Verify`, and `Return` on their own action; tracked `LastSubmittedByUserId` from `CorrectiveActionHistory` to block self-verification even after reassignment; enforced closed-action immutability.
- **P63-04 (Student Batch Instance Linkage)**: Updated `switchStudent` in `Views/Tasks/Details.cshtml` to dynamically bind `#btn-task-create-action` and `#btn-task-view-actions` to the active student's `AssessmentInstanceId`. Read-only inspection of `EduScopeDb_New` identified existing record `1A3D9FF6-3850-4C35-8C19-A14DECC25AEF` (`P63-ACTION-06 — Student Notebook Follow-up`) linked to `Adan Saeed (Roll: 12345)` (`CEB04C9A-C796-454F-983E-2A743B78A844`) under task `CD8D8DFB-81AE-4001-8A06-C6ECFE827FC9` (left untouched).
- **P63-05 (Navigation Deduplication)**: Standardized a single deduplicated `Daily Operations → Corrective Actions` (or `My Improvement Actions` for Teacher/Coordinator) navigation entry across all roles, scoping `PlatformAdmin` to explicit school support context.
- **Automated Verification (Hotfix):** Debug & Release builds clean (`0 warnings, 0 errors`), **70/70 Unit Tests**, **260/260 Integration Tests** (including 13 new regression tests), and **7/7 headless Chrome CDP hotfix checks** passing on disposable `EduScope_IT_*` databases.

---

## 10. Formal Product Owner Manual Acceptance (December 8, 2026)

- **Decision:** **Formally Accepted** (`TSK-603` marked **Done**).
- **Final Hotfix Manual Tests:**
  - `HT-63-01`: **PASS**
  - `HT-63-02`: **PASS**
  - `HT-63-03`: **PASS**
  - `HT-63-04`: **PASS**
  - `HT-63-05`: **PASS**
  - `HT-63-06`: **PASS**
  - `HT-63-07`: **PASS**
  - `HT-63-08`: **PASS**
- **Prior Phase 6.3 Manual Acceptance:** End-to-end corrective action workflow, teacher/observation privacy, scope/role authorization, validation, deadlines, and responsive UI all completed with zero remaining functional acceptance blockers.
- **Historical Data-Review Item (`HIST-CA-01`, Non-Blocking):**
  - **Corrective Action:** `P63-ACTION-06 — Student Notebook Follow-up`
  - **Action ID:** `1A3D9FF6-3850-4C35-8C19-A14DECC25AEF`
  - **Currently Linked Student:** `Adan Saeed`
  - **Intended Student:** Not independently confirmed (preserved untouched for manual administrative review; non-blocking for `TSK-603` acceptance).
