# EDUSCOPE — FINAL SECURITY CLOSURE: OBSERVATION RELEASE, MUTATION AUTHORIZATION & CROSS-SCHOOL QUERY ISOLATION

**Feature Branch:** `feature/print-debt-01-04-final-print-refinement`  
**Starting Feature Commit:** `4212a788985f1ab75df917e93b1ed292bd21c485`  
**Main Baseline (Unchanged):** `182744294a98998d66a9b6a48084c379efd6ed6e`  
**Status:** `InReview — Awaiting Product Owner Acceptance`

---

## 1. Security Blocker A — `CanReleaseObservation` & Mutation Lifecycle Closure

### Five Codex Release Failures Resolved
In `src/EduScope.Infrastructure/Services/ReviewEligibilityHelper.cs`:
1. **Observed Teacher + SeniorCoordinator (own observation):** Denied by checking `IsObservedTeacherSelf(inst, tenantContext)` **before** any positive role check.
2. **Observed Teacher + Principal (own observation):** Denied by `IsObservedTeacherSelf(inst, tenantContext)` precedence.
3. **Principal missing `SchoolId`:** Denied by requiring `tenantContext.SchoolId.HasValue && tenantContext.SchoolId.Value == inst.SchoolId` (via both `HasSupervisoryAuthority` and `CanReleaseObservation`).
4. **SeniorCoordinator missing `ActiveBranchId`:** Denied by requiring `tenantContext.ActiveBranchId.HasValue && tenantContext.ActiveBranchId.Value == inst.BranchId`.
5. **SeniorCoordinator assigned to a different `SchoolId`:** Denied by requiring `(!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId)` AND hardening `CurrentTenantContext.ResolveActiveBranchId()` (`src/EduScope.Infrastructure/Services/CurrentTenantContext.cs`) so an `X-Branch-Context` branch grant from another school is rejected when `SchoolId.HasValue && branch.SchoolId != SchoolId.Value`.

The same fail-closed `SchoolId` and `ActiveBranchId` requirements were applied to `CanActOnCurrentTier` (tier approval/return mutations), and `ObservationService.AcknowledgeObservationAsync` was hardened to require `TenantId != Guid.Empty && inst.TenantId == TenantId` and explicitly pass `isSupervisor: false`.

---

## 2. Security Blocker B — Cross-School Summary / List Queries & List-Detail Parity

- **`AssessmentExecutionService.GetTasksAsync` & `CanAccessTaskOccurrenceAsync`:** Converted ordered `else if` role branches into additive scope predicates enforcing `SchoolId` on branch supervisors, preserving assigned tasks and released self-target teacher observations without over-restriction or cross-school leakage, and redacting `TaskDto.ReturnReason` for self-target teacher occurrences.
- **`AssessmentExecutionService.GetAssessmentsListAsync`:** Converted ordered `else if` role branches into additive SQL predicates matching `CanReadAssessmentInstance` in both directions.
- **`ObservationService.BuildScopedSupervisoryQuery`:** Added `a.SchoolId == _tenantContext.SchoolId.Value` constraint on `isBranchSupervisor` (when `SchoolId.HasValue`).
- **`AssessmentReviewService.GetPendingReviewsAsync`:** Added `a.SchoolId == _tenantContext.SchoolId.Value` constraint on `isTier1Role || isSchoolAdmin` (when `SchoolId.HasValue`).

---

## 3. Source-to-PDF Fidelity Investigation (`final_07_long_teacher_observation.pdf`)

- **Finding:** The mid-word ending `Detailed pedagogical obse` on Paragraph 11 of `final_07_long_teacher_observation.pdf` was caused by `longOverall.slice(0, 1200)` in the earlier test fixture script `consolidated_final_audit.mjs` line 258, NOT by print/PDF truncation.
- **Re-Verification (`artifacts/print-debt-01-04-final-release-scope/fidelity_source_check.json` & `final_07_long_teacher_observation_full.pdf`):** Seeded an un-sliced 1,460-character 12-paragraph observation ending with `END_OF_LONG_OBSERVATION_MARKER_999`. Confirmed exact 1,460-char match between SQL `EvaluatorRemarks`, API JSON, HTML, and extracted PDF text (`final_07_long_teacher_observation_full.pdf`, 4 A4 pages, complete Paragraphs 11–12 and end marker on Page 2).

---

## 4. Verification Totals & Protected Databases

- **Debug & Release Builds:** `0` errors (18 pre-existing NuGet `NU1902`/`NU1903` advisories + 1 pre-existing `CS8601`).
- **Unit Tests (`EduScope.UnitTests`):** **148 / 148 passed** (`0` failed, `0` skipped).
- **SQL Server Integration Tests (`EduScope.IntegrationTests`):** **308 / 308 passed** (`0` failed, `0` skipped), including `PrintDebt01To04IntegrationTests` (`4 / 4`).
- **Live HTTP, SQL Mutation Proof & Chrome PDFs (`artifacts/print-debt-01-04-final-release-scope/`):**
  - Denied release attempts (`dualSrSelf`, `dualPrSelf`, `crossSchoolBranchGrant`, `plainCoordinator`, `unscopedPlatformAdmin`) all returned `403`/`404` with `IsReleased = false`, `ReleasedAtUtc = null`, `ReleasedByUserId = null`.
  - Cross-school conflicting branch grant (`School B` SeniorCoordinator with active `Branch A` grant + `X-Branch-Context` header) excluded `School A` records from `/api/v1/tasks`, `/api/v1/observations/supervisory`, `/api/v1/observations/awaiting-release`, `/api/v1/assessment-reviews/pending`, and `/api/v1/assessments`.
  - Non-target `Principal` and `SeniorCoordinator` releases returned `200 OK` with persisted `IsReleased = true`.
- **Protected Databases (`ANJUM-MAC`):** `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain `ONLINE` and untouched; zero new schema migrations.
