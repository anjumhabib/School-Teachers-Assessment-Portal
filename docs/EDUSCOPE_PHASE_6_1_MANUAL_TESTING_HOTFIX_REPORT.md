# EduScope — Phase 6.1 Product Owner Manual Testing Hotfix Report

**Status**: **TSK-601 Hotfix & Final Acceptance Fixes Implemented and Regression-Tested — Awaiting Product Owner Retest.**
**Branch**: `feature/phase-6-1-multi-tier-approval`
**Date**: 2026-12-05

---

## 0. Final Acceptance Update (2026-12-05)
- **`P61-04` Return Attribution**: `AssessmentInstanceDto` now exposes `ReturnedByName` and `ReturnedByRole` from `AssessmentApprovalHistory`; `Details.cshtml` displays `"Returned for Correction by {Name} ({Role})"` (or generic `"Returned for Correction"` when historical records lack history).
- **Revised Academic-Only Approval Policy**: `Principal`, `VicePrincipal`, `AcademicHead`, `SeniorCoordinator`, `HOD`, and `HeadOfDepartment` remain the sole academic reviewers (`Pending Reviews`). `Owner`, `PlatformAdmin` (requiring explicit tenant/branch support context on `/reviews`), and `SchoolAdmin` have read-only oversight (**Review Oversight**, `CanApprove = false`, `CanReturn = false`, `403` on mutation endpoints).
- **Full-Page Review & Approval History**: Added collapsible `#fullpage-approval-history-card` on `/tasks/{id}` updated per student in batch mode.
- **Template Builder Corrections (`TPL-01`..`TPL-04`)**: Documented in `docs/EDUSCOPE_TEMPLATE_BUILDER_CORRECTNESS_AND_REORDERING_REPORT.md`.

---

## 1. Defects Resolved & Root Causes

### `P61-01` — Rubric Optional Notes Incorrect After Submit, Refresh or Return
- **Database vs UI Finding**: Read-only SQL Server inspection of `EduScopeDb_New` (`P61-SINGLE-Teacher-01`, `P61-TWO-Teacher-01`) proved that **SQL Server `AssessmentResponses` persisted every criterion's notes under its exact `CriterionId` GUID** (`AA`/`BB`/`CC`/`DD`/`EE`, `GGGgg`/`GGG`/`BBB`/`CCC`/`AABBCC`/`EEE`). The template in `EduScopeDb_New` contained **two criteria sharing `Code = "A"`** (`12185A6C-...` and `C43E6C07-...`).
- **Root Cause**: In `src/EduScope.Web/Views/Tasks/Details.cshtml`, `gatherPayloadForInstance`, `syncInstanceResponsesInMemory`, and `switchStudent` matched responses using `(c.id && resp.criterionId === c.id) || (c.code && resp.criterionCode === c.code)`. When two criteria shared `Code = "A"`, `.find(...)` stopped on the first array element matching `criterionCode`, returning the wrong criterion's notes (or `null` when one had no note).
- **Resolution**: Added a single `findResponseByCriterion(responses, c)` helper in `Details.cshtml` that matches **strictly by immutable `criterionId` GUID** and only falls back to `criterionCode` if `criterionId` is absent on either side.

### `P61-02` — Unauthorized Tier 2 Buttons Remain on Full-Page Assessment (`/tasks/{id}`)
- **Root Cause**: On `DOMContentLoaded`, `switchStudent` called `updateUIForStudentState`, which unconditionally set `supervisor-actions-bar` (`inline-flex`) and `callout-supervisor-review` (`flex`) for any `isSupervisor && (status === 'Submitted' || status === 'UnderReview')`, overriding the Razor tier check and leaving active Approve/Return buttons and confirmation modals on `/tasks/{id}` for Tier 1 reviewers after Tier 1 approval.
- **Tier Authorization Before vs After**:
  - *Before*: `Details.cshtml` used separate Razor-only role heuristics that were overwritten on `DOMContentLoaded` by `updateUIForStudentState`.
  - *After*: Created shared `ReviewEligibilityHelper` (`src/EduScope.Infrastructure/Services/ReviewEligibilityHelper.cs`) used by both `AssessmentReviewService` and `AssessmentExecutionService`. `AssessmentInstanceDto` now exposes authoritative `CanApprove`, `CanReturn`, `CannotReviewReason`, and `ApprovalStatusLabel`. `Details.cshtml` (`Razor`, `updateUIForStudentState`, `openSupervisorApproveModal`, `openSupervisorReturnModal`) strictly obeys `inst.canApprove` and `inst.canReturn` across initial load, student batch switching, and post-transition reloads.

### `P61-03` — `Owner` and `PlatformAdmin` Cannot Discover Pending Reviews
- **Root Cause**: `NavigationService.GetNavigationSections` and `GetBottomNavigation` omitted `/reviews` (`Pending Reviews`) for `Owner`, `PlatformAdmin`, and `SchoolAdmin`, and `GetBottomNavigation` fell through to the `Principal` menu for `ManagementViewer`.
- **Resolution**: Added `Pending Reviews` (`/reviews`) to `PlatformAdmin`, `Owner`, and `SchoolAdmin` in `GetNavigationSections`, added `Reviews` to `PlatformAdmin`, `Owner`, and `SchoolAdmin` in `GetBottomNavigation`, and added an explicit read-only `ManagementViewer` bottom nav (`Overview`, `Analytics`, `Reports`) excluding `/reviews` and `/assignments`.

---

## 2. Exact Source Files Modified
- `src/EduScope.Contracts/Tasks/TaskContracts.cs` (`CanApprove`, `CanReturn`, `CannotReviewReason` on `AssessmentInstanceDto`)
- `src/EduScope.Infrastructure/Services/ReviewEligibilityHelper.cs` (new shared authoritative eligibility evaluator)
- `src/EduScope.Infrastructure/Services/AssessmentReviewService.cs` (delegates eligibility evaluation to `ReviewEligibilityHelper`)
- `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs` (includes `ApprovalHistory` in `GetTaskDetailsAsync`; populates `CanApprove`/`CanReturn`/`CannotReviewReason` via `ReviewEligibilityHelper`)
- `src/EduScope.Web/Services/NavigationService.cs` (added `/reviews` for `Owner`, `PlatformAdmin`, `SchoolAdmin`; isolated `ManagementViewer` bottom nav)
- `src/EduScope.Web/Views/Tasks/Details.cshtml` (`findResponseByCriterion` GUID matching; authoritative `canApprove`/`canReturn` UI & modal guards; `supervisory review` wording)
- `tests/EduScope.IntegrationTests/Phase61NavigationTests.cs` (role navigation matrix tests)
- `tests/EduScope.IntegrationTests/Phase61HotfixRegressionTests.cs` (duplicate-code notes persistence, `TaskDetailDto` `CanApprove`/`CanReturn`, `MT-61-09` SingleTier shared & concurrent eligibility)

---

## 3. All-Role Verification Matrix

| Role | SingleTier | TwoTier Tier 1 | TwoTier Tier 2 | Navigation (`/reviews`) | Rubric Notes Visibility |
| :--- | :---: | :---: | :---: | :---: | :--- |
| `Principal` | Yes | Read-only | Yes | Yes | Read-only |
| `AcademicHead` | Yes | Read-only | Yes | Yes | Read-only |
| `SeniorCoordinator` | Yes | Yes | Read-only | Yes | Read-only |
| `HOD` | Yes | Yes | Read-only | Yes | Read-only |
| `SchoolAdmin` | Yes | Read-only | Read-only | Yes | Read-only |
| `Owner` | Yes | Read-only | Yes | Yes | Read-only |
| `PlatformAdmin` | Yes | Read-only | Yes | Yes | Read-only |
| `Coordinator` | No (`403`) | No (`403`) | No (`403`) | Excluded | Editable Draft/Returned only |
| `Teacher` | No (`403`) | No (`403`) | No (`403`) | Excluded | Approved observations only |

---

## 4. Automated & Browser Verification Results
- **Debug & Release Builds**: `0 Warnings, 0 Errors`.
- **Unit Tests**: **62 / 62 Passed** (`EduScope.UnitTests`, 131 ms).
- **Integration Tests — Run 1**: **211 / 211 Passed** (1m 3s).
- **Integration Tests — Run 2**: **211 / 211 Passed** (53s).
- **Puppeteer Browser Verification** (disposable `EduScope_IT_P61_Browser`, dropped afterward):
  - `P61-01` (duplicate code `A` notes across Draft, Reload, Submit): **PASS**.
  - `P61-02` (Farah Tier 1 approve on `/tasks/{id}` -> zero Tier 2 buttons/modals): **PASS**.
  - `P61-03` (`Owner` & `PlatformAdmin` discover & open `/reviews`; `Coordinator` & `Teacher` excluded): **PASS**.
  - `Principal` Tier 2 finalize on `/tasks/{id}` + `320px`, `375px`, `390px`, `768px`, `1280px` zero overflow: **PASS**.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` untouched by automated tests/mutations.

---

## 5. Product Owner Retest Checklist (`EduScopeDb_New`)
1. **Retest `P61-01` (Notes)**: Log in as `sana@greenfield.edu.pk` → open `P61-SINGLE-Teacher-01` / `P61-TWO-Teacher-01` (or create a new assessment with the same rubric) → verify every criterion shows its own exact notes (`AA`, `BB`, `CC`, `DD`, `EE` / `GGGgg`, `GGG`, `BBB`, `CCC`, `AABBCC`, `EEE`) after Draft, Submit, Refresh, and Return.
2. **Retest `P61-02` / `MT-61-07` / `MT-61-11` (Full-Page Tier Actions)**: Under `TwoTier`, have `farah@greenfield.edu.pk` approve Tier 1 on `/tasks/{id}` → verify header and callout Approve/Return buttons disappear immediately and `Awaiting Principal Approval (Read-Only Supervisory View)` is shown. Then log in as `nadia@greenfield.edu.pk`, verify Tier 2 buttons appear on both `/reviews` drawer and `/tasks/{id}`, and finalize.
3. **Retest `P61-03` / `MT-61-10` (Navigation)**: Log in as `owner@greenfield.edu.pk` and `admin@eduscope.app` → verify **Pending Reviews** appears in the sidebar (and mobile bottom nav) and opens `/reviews`.
4. **Retest `MT-61-12` (Responsive)**: Verify `/reviews` drawer and `/tasks/{id}` at narrow mobile and desktop widths with zero horizontal overflow.
