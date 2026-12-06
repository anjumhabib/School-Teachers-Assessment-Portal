# EduScope — Phase 6.3 (TSK-603): Corrective Actions Tracker Completion Report

**Task:** `TSK-603` — Corrective Actions Tracker  
**Branch:** `feature/phase-6-3-corrective-actions-tracker`  
**Base Main Commit:** `5985a40434efb377c263049b1d34c0489697cdfe`  
**Status:** **InReview — Awaiting Product Owner Migration Authorization and Manual Acceptance**  
**Date:** December 6, 2026  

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
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New` (verified at `20261205085216_Phase62ObservationReleaseAndFeedback`), and `EduScope_IT_20261130_074913_77806c05` remain **strictly untouched**.

---

## 7. Migration Deployment Instructions (For Product Owner)

1. Take a verified backup of `EduScopeDb_New` on `ANJUM-MAC`.
2. Execute the idempotent SQL script `docs/migrations/20261206170811_Phase63CorrectiveActionsTracker_Idempotent.sql` against `EduScopeDb_New` (or run `dotnet ef database update` after backup).
3. Verify `__EFMigrationsHistory` contains `20261206170811_Phase63CorrectiveActionsTracker`.

---

## 8. Product Owner Manual Test Checklist

1. **Create Action from Approved Observation**: Log in as Principal Nadia (`nadia@greenfield.edu.pk`), open an approved observation (`/observations/{id}`), click **Create Improvement Action**, assign to Ayesha Malik with High priority and future due date, and verify creation.
2. **Teacher Workflow & Evidence**: Log in as Teacher Ayesha (`ayesha@greenfield.edu.pk`), open **My Improvement Actions** (`/corrective-actions`), click **Start Work**, post a progress update with an attachment, and click **Submit for Verification**.
3. **Return & Resubmit**: As Nadia, click **Return for More Work** with a reason; verify Ayesha sees the return banner and resubmits.
4. **Verify & Close + History**: As Nadia, click **Verify & Close**; verify status becomes **Completed** and the full timeline is preserved.
5. **Privacy Check**: Log in as Teacher Bilal (`bilal@greenfield.edu.pk`) and confirm Ayesha's action is neither listed nor accessible by direct URL.
6. **Unreleased Observation Privacy**: Switch school release policy to `ManualRelease`, approve an observation without releasing it, create an action for the teacher, and confirm the teacher cannot see it until released.
