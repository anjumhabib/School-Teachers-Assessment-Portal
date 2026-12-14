# EDUSCOPE — PRINT-DEBT-01..04 FINAL CONSOLIDATED SECURITY, AUTHORIZATION & PRINT ACCEPTANCE REMEDIATION

**Feature Branch:** `feature/print-debt-01-04-final-print-refinement`  
**Starting Feature Commit:** `25134f548e2af1cd5fcd41e995176e87363fdb6d`  
**Main Baseline (Unchanged):** `182744294a98998d66a9b6a48084c379efd6ed6e`  
**Status:** `InReview — Awaiting Product Owner Acceptance`

---

## 1. Original Codex Findings & Threat Model

Following Codex's audit (`docs/EDUSCOPE_PRINT_DEBT_01_04_CODEX_FINAL_HOTFIX_ACCEPTANCE_AUDIT.md`), three blocking security issues and three nonblocking print-layout/wording items were addressed together in one pass:

1. **Blocker 1 — Dual-Role Observed-Teacher Confidentiality:** `HasSupervisoryAuthority` ran before checking whether the authenticated user was the observed teacher (`TargetType == Teacher && TargetId == UserId`), allowing a dual-role `Teacher + SeniorCoordinator` or `Teacher + Principal` to view internal `ApprovalHistory` and bypass the unreleased observation gate on their own observation.
2. **Blocker 2 — Generic Assessment List/Detail Authorization & Missing Scope Fail-Closed Checks:** `GetAssessmentsListAsync` applied the released-teacher filter only to teacher-only callers, `GetAssessmentInstanceAsync` lacked Coordinator branch checks, `HasSupervisoryAuthority` tolerated null `SchoolId` / `ActiveBranchId` and empty `PlatformAdmin` `TenantId`, and list vs detail policies differed.
3. **Blocker 3 — Review Drawer & Parent Task Return Reason:** `GET /api/v1/assessment-reviews/{id}` (`AssessmentReviewService.GetReviewDetailAsync`) and `TaskDto.ReturnReason` (`AssessmentExecutionService.MapToTaskDto`) had independent projections outside `CanViewInternalApprovalHistory`.
4. **Nonblocking Print Fixes:**
   - **Teacher Observation Heading Pagination:** `Views/Observations/Details.cshtml` heading `Observation Rubric & Feedback` could strand on Page 1 while prompts moved to Page 2.
   - **Supervisor Signature Spacing:** Compacted `.print-signature-grid` / `.print-signature-box` / `.print-signature-line` in `wwwroot/css/site.css` while preserving alignment and legibility.
   - **Misleading Rubric Item Count:** Replaced `"0 assessment item(s)"` on unscored rubrics with accurate displayed-leaf prompt counts (`"4 rubric prompts (unscored)"` and `"7 scored items, 5 qualitative prompts"`).

---

## 2. Final Centralized Security Policy

Implemented in `src/EduScope.Infrastructure/Services/ReviewEligibilityHelper.cs`:
- **`IsObservedTeacherSelf(inst, tenantContext)`**: `inst.TargetType == AssessmentTargetType.Teacher && UserId.HasValue && UserId != Guid.Empty && inst.TargetId == UserId`.
- **`HasSupervisoryAuthority(inst, tenantContext)`**:
  1. Denies if `IsObservedTeacherSelf` is `true` (self-target confidentiality takes precedence over every role).
  2. Fails closed if `TenantId == Guid.Empty || inst.TenantId != TenantId` (including `PlatformAdmin`, enforcing explicit support tenant context).
  3. Requires explicit `SchoolId == inst.SchoolId` for `Principal`/`AcademicHead` and `ActiveBranchId == inst.BranchId` for `SeniorCoordinator`/`HOD`/`SchoolAdmin`.
- **`CanReadAssessmentInstance(inst, tenantContext)`**: Single record-level read policy applied identically to both `GetAssessmentInstanceAsync` and `GetAssessmentsListAsync` (alongside SQL-level filtering) as well as `GetTaskDetailsAsync`. For self-target teacher observations, enforces `Status == Approved && IsReleased` regardless of any additional roles. For plain `Coordinator`, allows branch-scoped student assessments and assigned tasks, never other teachers' observations.
- **`CanViewInternalApprovalHistory(inst, tenantContext)`**: Denies `IsObservedTeacherSelf`; permits non-target supervisors (`HasSupervisoryAuthority`), assigned non-target evaluators (`EvaluatorUserId == uid || AssigneeUserId == uid`, preserving Phase 6.1 return attribution), and authorized student assessments.
- **Parent `TaskDto.ReturnReason`**: Redacted to `null` in `AssessmentExecutionService.MapToTaskDto` whenever `occ.TargetType == AssessmentTargetType.Teacher && occ.TargetId == UserId`.

---

## 3. Verification Results

- **Debug Build (`dotnet build EduScope.slnx --configuration Debug`)**: `0` errors.
- **Release Build (`dotnet build EduScope.slnx --configuration Release`)**: `0` errors (18 pre-existing NuGet `NU1902`/`NU1903` advisories + 1 pre-existing `CS8601` in `AssessmentExecutionService.cs`).
- **Unit Tests (`EduScope.UnitTests`)**: **148 / 148 passed** (`0` failed, `0` skipped).
- **SQL Server Integration Tests (`EduScope.IntegrationTests`)**: **308 / 308 passed** (`0` failed, `0` skipped), including `PrintDebt01To04IntegrationTests` (`4 / 4`) and `Phase61TemplateAndReviewFinalTests` (`2 / 2`).
- **Authenticated HTTP & Chrome Print-to-PDF Verification** (on disposable `EduScope_IT_Consolidated_20261211_130519_c5903f7d`, dropped cleanly afterward):
  - Evidence folder: `artifacts/print-debt-01-04-consolidated-final/`
  - `http_privacy_assertions.json` & `raw_http_evidence/`: Confirmed dual-role `Teacher + SeniorCoordinator` receives `404`/`403` when unreleased, `200` without `PRIVATE_SELF_TIER1_41001` or `PRIVATE_SELF_RETURN_41002` when released (while retaining `PRIVATE_SUPERVISOR_NOTE_41003`), `403` on `/api/v1/assessment-reviews/{id}`, and unscoped `PlatformAdmin` receives `404`/`403`.
  - **8 Authenticated Chrome PDFs (`pdf_inspection.json`)**:
    - `final_01_ordinary_teacher_released.pdf` (2p, A4): Heading `Observation Rubric & Feedback` stays with prompts 1–3 on p. 1.
    - `final_02_dual_sr_coord_released.pdf` (1p, A4): `4 rubric prompts (unscored)`, zero restricted markers.
    - `final_03_dual_principal_released.pdf` (1p, A4): `4 rubric prompts (unscored)`, zero restricted markers.
    - `final_04_supervisor_short_obs.pdf` (2p, A4): Full 3-entry `Decision History` with all markers preserved.
    - `final_05_alpha_approved_mixed_count.pdf` (4p, A4): `7 scored items, 5 qualitative prompts`.
    - `final_06_blank_rubric.pdf` (2p, A4): Clean 2-page blank form, zero student data.
    - `final_07_long_teacher_observation.pdf` (4p, A4): Multi-page rubric heading stays with criteria 1–4.
    - `final_08_alpha_mobile320.pdf` (4p, A4): `320x800` viewport print, zero clipping.
- **Protected Databases (`ANJUM-MAC`)**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` remain `ONLINE` and untouched; zero new migrations.
