# EduScope — Template Builder Correctness, Scoring Rules & Rubric Reordering Report

**Branch**: `feature/phase-6-1-multi-tier-approval`  
**Date**: 2026-12-05  
**Scope**: `TPL-01`, `TPL-02`, `TPL-03`, `TPL-04`, plus final Phase 6.1 acceptance fixes (`P61-04`, academic-only approval policy, full-page approval history).

---

## 1. Template Builder Defects Resolved

### `TPL-01` — Unchecked `Required` (and Boolean Flags) Saving as `true`
- **Root Cause**: Unchecked HTML checkboxes omit their field from `application/x-www-form-urlencoded` form posts. When ASP.NET Core MVC bound `CreateCriterionRequest` / `UpdateCriterionRequest`, `IsRequired` fell back to its C# default (`true`) whenever unchecked.
- **Resolution**: Added `<input type="hidden" name="..." value="false" />` companions before all 6 boolean checkboxes (`IsRequired`, `AllowNotApplicable`, `AllowRemarks`, `RequireRemarks`, `AllowEvidence`, `RequireEvidence`) in both Add and Edit modals in `src/EduScope.Web/Views/Templates/Builder.cshtml`. Added `MinScore` input to Add modal and reset defaults cleanly in `openAddCriterionModal` / `openEditCriterionModal`.

### `TPL-02` — Editing a Child Criterion Detached It to Root Level
- **Root Cause**: `Builder.cshtml`'s Edit modal did not submit `ParentId`, so `UpdateCriterionRequest.ParentId` bound as `null`, and `TemplateService.UpdateCriterionAsync` unconditionally overwrote `criterion.ParentId = request.ParentId`.
- **Resolution**: Added `bool UpdateParent { get; set; } = false` to `UpdateCriterionRequest` (`src/EduScope.Contracts/Templates/TemplateContracts.cs`) and guarded `TemplateService.UpdateCriterionAsync` so `ParentId` is only modified when `request.UpdateParent == true`. Editing criterion fields now strictly preserves `ParentId` and `DisplayOrder`.

### `TPL-03` — `None/Group` & `Informational` Scoring Configuration
- **Root Cause**: Selecting `NoneGroup` or `Informational` still displayed and submitted `MinScore`, `MaxScore`, `Weight`, and `IsRequired = true`.
- **Resolution**:
  - Client (`Builder.cshtml` `applyScoringModeRules`): Automatically switches `ScoringMode` to `NoneGroup` when `ResponseType == Informational`; hides and disables `MinScore`, `MaxScore`, `Weight`, `IsRequired`, `AllowNotApplicable`, `RequireRemarks`, `RequireEvidence` for `NoneGroup`; hides `MinScore`/`MaxScore`/`IsRequired` while preserving `Weight` for `Derived`; keeps all scoring fields active for `Direct`/`Hybrid` without clearing existing values before save.
  - Server (`TemplateService.NormalizeAndValidateCriterionScoring`): Authoritatively normalizes `Informational` -> `NoneGroup` (with `MinScore = 0`, `MaxScore = 0`, `Weight = 0`, `IsRequired = false`), normalizes `Derived` (`MinScore = 0`, `MaxScore = 0`, `IsRequired = false`), and validates `MaxScore >= MinScore` and `Weight >= 0`.

### `TPL-04` — Rubric Tree Drag-and-Drop & Keyboard/Button Reordering
- **Backend**:
  - Added `HierarchyNodeInput` and `SaveTemplateHierarchyRequest` in `TemplateContracts.cs`.
  - Added `SaveHierarchyAsync` to `ITemplateService` / `TemplateService.cs`: enforces Draft-only immutability, verifies exact criterion set membership for the target `TemplateVersionId`, runs `TemplateHierarchyValidator.ValidateNoCycles` across the full proposed parent map, normalizes sibling `DisplayOrder` (`1..N`), and persists atomically in a single transaction.
  - Exposed `PUT /api/v1/assessment-templates/{id:guid}/versions/{versionId:guid}/hierarchy` in `AssessmentTemplatesController.cs`, `SaveTemplateHierarchyAsync` in `EduScopeApiClient.cs`, and MVC proxy `POST /templates/{id:guid}/versions/{versionId:guid}/hierarchy` in `TemplatesController.cs`.
- **Frontend (`Builder.cshtml`)**:
  - Added **⇄ Rearrange Rubric** button (`#btn-rearrange-rubric`) and `#rearrange-rubric-panel` for Draft versions.
  - Supports HTML5 drag-and-drop (before/after/inside drop zones with cycle prevention) plus accessible keyboard/touch fallback buttons (`↑` Move Up, `↓` Move Down, `→` Indent into previous sibling, `←` Outdent to parent level), `↩ Undo`, `Cancel`, and `✓ Save Arrangement`.

---

## 2. Verification Summary

- **Builds**: Clean Debug & Release builds (`dotnet build EduScope.slnx --configuration Debug` and `Release`, 0 errors).
- **Unit Tests**: **62 / 62 passing**.
- **Integration Tests**: **213 / 213 passing across two consecutive full runs** (including `Phase61TemplateAndReviewFinalTests` covering `P61-04`, batch isolation, `TPL-01`..`TPL-04`, cycle rejection, published immutability, and role matrix).
- **Browser Verification (Puppeteer on disposable `EduScope_IT_P61_Browser`)**:
  - Verified `PlatformAdmin`, `Principal`, `SeniorCoordinator`, `HOD`, `Coordinator`, and `Teacher` navigation.
  - Verified `P61-04` HOD Tier 1 return attribution (`Returned for Correction by Kamran Saeed (HOD)`), collapsible full-page history expansion, and batch student isolation.
  - Verified `TPL-01` (unchecked `Required`), `TPL-02` (child `G1.1` edit preserves parent `G1`), `TPL-03` (`Informational` -> `NoneGroup` dynamic field hiding), `TPL-04` (reordering `G1` above `C1` and persisting), and zero horizontal overflow (`320px` and `1280px`).
