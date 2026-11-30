# Phase 4 Critical Hotfix — Manual Test Defects, Root Causes & Fixes

**Document Version:** 1.0  
**Date:** 2026-11-18  
**Scope:** Investigation, Root Cause Analysis, Implementation, and Test Verification for BUG-401 through BUG-409.  
**Solution:** `EduScope.slnx` (.NET 10 LTS, EF Core 10, SQL Server, ASP.NET Core MVC + Vite TypeScript).

---

## Executive Summary

During manual testing in Visual Studio 2026 following Phase 4 delivery, nine critical issues were identified across Assessment Template Management, Criterion Tree Editing, Score Preview Calculation, Teacher Form Navigation, Assignment Scoping, Draft Persistence, Submission Workflows, and Supervisor Review.

All nine defects have been investigated, systematically corrected at both backend and frontend layers, verified with automated unit and integration tests (128 total passing: 30 Unit Tests, 98 Integration Tests), and validated end-to-end via automated browser runs.

---

## Defect Matrix & Status Summary

| Defect ID | Severity | Area | Description | Root Cause | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **BUG-401** | High | Templates MVC | Missing Edit Template functionality | View lacked Edit button/modal; Controller lacked POST `/templates/{id}/update` action. | **Resolved** |
| **BUG-402** | High | Template Builder | Missing Criterion Edit functionality | Builder criterion nodes lacked Edit button/modal; no client interaction hook for editing draft criteria. | **Resolved** |
| **BUG-403** | Critical | Template Builder | Move Up/Down breaks criterion hierarchy | `MoveCriterionAsync` previously reparented sibling nodes to root when navigating boundaries. | **Resolved** |
| **BUG-404** | High | Preview Calculation | Preview recalculate returns 404 | Frontend called API directly without proxy; missing MVC POST `/templates/preview-calculate` route. | **Resolved** |
| **BUG-405** | High | Navigation | Teacher Forms missing from sidebar | `NavigationService.cs` omitted Teacher Forms from Principal, Coordinator, and School Admin roles. | **Resolved** |
| **BUG-406** | High | Teacher Forms | Assignment dialog lacks Grade scoping | Section list was unfiltered, subjects had duplicate entries, and Grade dropdown was missing. | **Resolved** |
| **BUG-407** | Critical | Teacher Forms | Save Draft does not persist data | NoneGroup criteria were skipped by view rendering; form keys were misparsed by controller. | **Resolved** |
| **BUG-408** | Critical | Teacher Forms | Submit does nothing / data lost | Required questions skipped inputs; status transition did not persist responses or timestamp. | **Resolved** |
| **BUG-409** | High | Teacher Forms | Supervisor review blocked | Missing supervisor review action on MVC controller and missing review card in view. | **Resolved** |

---

## Detailed Root Cause Analysis & Technical Solutions

### BUG-401 — Missing Assessment Template Edit Functionality
- **Symptom:** On `/templates`, administrators and coordinators had no button or dialog to edit template properties (Title, Description, Category, TargetRole, etc.) on draft templates.
- **Root Cause:** `TemplatesController.cs` did not implement an update action, and `Views/Templates/Index.cshtml` lacked an Edit trigger and modal.
- **Fix:**
  1. Added `[HttpPost("{id}/update")]` action in `TemplatesController.cs` validating inputs, handling concurrency, and delegating to `_apiClient.UpdateTemplateAsync`.
  2. Added "Edit" button to table row actions with data attributes (`data-id`, `data-title`, `data-category`, etc.).
  3. Added Bootstrap modal `#modal-edit-template` in `Index.cshtml` and `openEditTemplateModal(btn)` helper.

### BUG-402 — Missing Criterion Edit Functionality
- **Symptom:** In the criterion tree builder (`/templates/{id}/builder`), criteria nodes only showed Add Child and Delete buttons. There was no way to edit an existing criterion's code, title, weight, or response type.
- **Root Cause:** `Views/Templates/_CriterionNode.cshtml` lacked an Edit button; `Views/Templates/Builder.cshtml` lacked the modal dialog.
- **Fix:**
  1. Added an Edit button (pen icon) on draft criteria in `_CriterionNode.cshtml` carrying all criterion attributes (`data-criterion-id`, `data-code`, `data-title`, `data-scoring-mode`, `data-weight`, etc.).
  2. Implemented `#modal-edit-criterion` modal in `Builder.cshtml` with all form fields and rule checkboxes.
  3. Added `openEditCriterionModal(btn)` to populate and open the modal seamlessly.

### BUG-403 — Move Up/Down Breaks Criterion Hierarchy
- **Symptom:** Clicking Move Up or Move Down on a nested child criterion caused it to lose its `ParentId` and jump to the root level. Reordering a parent criterion also disrupted its children.
- **Root Cause:** In `TemplateService.MoveCriterionAsync`, logic allowed reparenting whenever a boundary was crossed or sibling order shifted. Sibling reordering was coupled with reparenting.
- **Fix:**
  1. Updated `MoveCriterionRequest` in `EduScope.Contracts` to include `public bool ChangeParent { get; set; }`.
  2. Refactored `TemplateService.MoveCriterionAsync` to strictly decouple sibling reordering from reparenting. When `Direction` is `"up"` or `"down"`, the service strictly operates on siblings sharing the identical `ParentId` using continuous 1..N order indexing. Reparenting only occurs if `ChangeParent == true` or `Direction == "reparent"`.

### BUG-404 — Assessment Preview Score Recalculation Returns 404
- **Symptom:** In `/templates/{id}/preview`, clicking "Recalculate Score" resulted in an HTTP 404 error in the browser network console.
- **Root Cause:** JavaScript on the preview page attempted to POST to `/api/v1/assessment-templates/preview-calculate` on the Web origin (port 7172), but that endpoint only exists on the API origin (port 7055). No proxy action existed on `TemplatesController`.
- **Fix:**
  1. Added `[HttpPost("preview-calculate")]` action to `TemplatesController.cs` that proxies calculation requests through `_apiClient.PreviewCalculateScoreAsync`.
  2. Updated `Preview.cshtml` fetch target to call the same-origin `/templates/preview-calculate` endpoint.

### BUG-405 — Teacher Forms Missing from Sidebar Navigation
- **Symptom:** Principals, Coordinators, HODs, and School Admins could not find the "Teacher Forms" link in the navigation menu.
- **Root Cause:** `NavigationService.cs` only exposed `/teacher-forms` to teachers (`isTeacher == true`), omitting administrative and supervisory roles who need to assign and review declarations.
- **Fix:**
  1. Updated `NavigationService.cs` to add the "Teacher Forms" navigation item for `Principal`, `SeniorCoordinator`, `Coordinator`, `HOD`, and `SchoolAdmin`.
  2. Added dedicated navigation entries in the desktop sidebar and bottom mobile navigation bars.

### BUG-406 — Teacher Form Assignment Dialog Scoping Issues
- **Symptom:** The "+ Assign New Form" modal lacked a Grade/Class selector, showed all school sections without filtering, listed duplicate subjects, and did not scope teachers properly.
- **Root Cause:** `TeacherFormsController.Index` did not query grades, returned raw un-deduplicated subjects, and the view lacked cascading filter logic.
- **Fix:**
  1. In `TeacherFormsController.Index`, fetched grades via `_apiClient.GetGradesAsync()`, deduplicated subjects using `.DistinctBy(s => new { s.Name, s.Code })`, and passed full section metadata to the view.
  2. In `Views/TeacherForms/Index.cshtml`, added `#assign-grade-select` and implemented `filterAssignSections()` JavaScript function that shows only sections belonging to the selected grade.

### BUG-407 & BUG-408 — Teacher Save Draft & Submit Workflow Failures
- **Symptom:** When a teacher opened an assigned form, criteria inputs were missing. Clicking "Save Draft" or "Submit Report" reloaded the form with blank/default values; submitted forms never appeared under "Submitted Declarations".
- **Root Cause:**
  1. In `Views/TeacherForms/_TeacherFormFillItem.cshtml`, line 8 evaluated `bool isGroup = Model.ScoringMode == CriterionScoringMode.NoneGroup;`. Because all criteria in template `TMP-103` had `ScoringMode = NoneGroup`, the view treated every criterion as an uneditable group and rendered zero inputs!
  2. In `TeacherFormsController.ExtractSubmissionRequest`, form field keys like `criterion_na_reason_<guid>` were split by `_` and parsed with `parts[2]`, which returned `"reason"` instead of the criterion GUID.
  3. `TeacherFormService.AssignFormAsync` did not initialize placeholder response records for published template criteria.
  4. `TeacherFormService.SaveDraftAsync` and `SubmitFormAsync` lacked support for supervisor assistance/override.
- **Fix:**
  1. Corrected `_TeacherFormFillItem.cshtml` to only treat nodes with children as non-input groups: `bool isGroup = Model.Children != null && Model.Children.Any();`. Leaf criteria now render rating, choice, text, and numeric controls.
  2. Fixed `ExtractSubmissionRequest` to parse the criterion GUID using `parts[^1]` across all field types.
  3. Updated `TeacherFormService.AssignFormAsync` to eagerly load `Criteria` and populate initial `TeacherFormResponse` rows.
  4. Updated `SaveDraftAsync` and `SubmitFormAsync` with proper validation, status setting to `"Submitted"`, and timestamp recording.

### BUG-409 — Supervisor Review Blocked
- **Symptom:** Submitted declarations could not be reviewed by supervisors; no review action or UI card existed.
- **Root Cause:** No review action existed on `TeacherFormsController.cs`, and `Views/TeacherForms/View.cshtml` lacked a supervisor review form.
- **Fix:**
  1. Added `ReviewTeacherFormAsync(Guid id, string? reviewRemarks, CancellationToken ct)` to `IEduScopeApiClient` and `EduScopeApiClient`.
  2. Implemented `[HttpPost("{id}/review")]` action in `TeacherFormsController.cs`.
  3. Added Supervisor Review card in `Views/TeacherForms/View.cshtml` with remarks input and "Complete Review & Acknowledge" button.
  4. Updated "Submitted Declarations" tab in `Index.cshtml` to render a "Review Form" action for supervisors.

---

## Test Verification

### Automated Test Suite
- **Unit Tests:** `EduScope.UnitTests` — **30 passed, 0 failed** (175 ms).
- **Integration Tests:** `EduScope.IntegrationTests` — **98 passed, 0 failed** (2m 42s).
- **Total:** **128 passed, 0 failed**.

### Hotfix Integration Tests (`Phase4HotfixTests.cs`)
1. `Hotfix_BUG405_TeacherForms_Visible_In_Navigation_For_Authorized_Roles` — **Passed**
2. `Hotfix_BUG401_Template_Update_Persists_Changes` — **Passed**
3. `Hotfix_BUG402_Criterion_Update_Persists_Changes` — **Passed**
4. `Hotfix_BUG403_Criterion_MoveUpDown_Preserves_ParentId` — **Passed**
5. `Hotfix_BUG404_Preview_Calculate_Proxied_Successfully` — **Passed**
6. `Hotfix_BUG406_TeacherForm_Assign_Scoped_Correctly` — **Passed**
7. `Hotfix_BUG407_BUG408_BUG409_TeacherForm_Draft_Submit_And_SupervisorReview` — **Passed**

---

## Phase 4 Final Hotfix: BUG-410 & BUG-411 Root Cause Analysis & Solutions

Following user manual testing in Visual Studio 2026, 7 of 9 acceptance scenarios passed cleanly, but two issues remained:

| Defect ID | Severity | Area | Description | Root Cause | Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **BUG-410** | High | Preview Scoring | Submitted response values incorrect & duplicate requests sent | DOM selector queried first radio instead of `:checked`; dual `input` and `change` event listeners fired per interaction; stale in-flight async requests caused race conditions. | **Resolved** |
| **BUG-411** | High | Templates MVC | Active checkbox does not persist & Archive action missing | HTML form omitted unchecked checkbox; DTO defaulted `IsActive = true`; controller didn't parse missing checkbox; table lacked status badge & archive modal. | **Resolved** |

### BUG-410 — Preview Scoring State & Duplicate Requests

#### Root Cause Analysis
1. **Radio Button Selector Bug**:
   In `Views/Templates/Preview.cshtml`, `collectResponses()` used:
   ```javascript
   const valInput = el.querySelector('.preview-score-input');
   ```
   For radio groups (Yes/No and Rating 1..5), multiple input elements share the `.preview-score-input` class. `querySelector` always returned the very first element in DOM order (the "Yes" radio button, `value="1"`), completely ignoring which radio button was actually selected.
2. **Numeric Truthiness Bug**:
   When reading numeric values, code like `if (valInput && valInput.value)` treated `0` (for "No") as falsy in JavaScript, preventing `numericScore = 0` from being serialized.
3. **Duplicate Event Listeners**:
   The view attached BOTH `addEventListener('input', calculateScore)` and `addEventListener('change', calculateScore)` to every single input. A radio button or select change fired both events consecutively, causing 2 identical HTTP requests.
4. **Race Conditions**:
   Recalculations lacked an `AbortController` or sequence identifier, allowing slower earlier HTTP responses to overwrite newer responses.

#### Solution & Fixes
1. **Radio Selector & Parsing**:
   Updated `collectResponses()` in `Views/Templates/Preview.cshtml` to inspect radio buttons explicitly:
   ```javascript
   const checkedRadio = el.querySelector('input[type="radio"]:checked');
   if (checkedRadio) {
       const num = parseFloat(checkedRadio.value);
       if (!isNaN(num)) numericScore = num;
       stringValue = checkedRadio.getAttribute('data-display-value') || checkedRadio.value;
   }
   ```
2. **Explicit Markup in `_PreviewCriterionItem.cshtml`**:
   Updated Yes/No radio controls:
   - Yes: `value="1"`, `data-display-value="Yes"`
   - No: `value="0"`, `data-display-value="No"`
3. **Scoring Engine Direct Evaluation**:
   In `AssessmentScoreCalculator.cs`, ensured Direct and Hybrid calculation rules evaluate binary criteria where `NumericScore.Value > 0` awards `criterion.MaxScore`, and `0` awards `criterion.MinScore`.
4. **Event Delegation & Debouncing**:
   Replaced individual element bindings with single event delegation on `#preview-form`:
   - `change` listener: fires immediately on radios, checkboxes, and select dropdowns.
   - `input` listener: debounced by 250ms for text, textarea, and numeric inputs.
5. **Sequential Abort Controller**:
   Implemented `currentCalculationId` sequence counter and `calculationAbortController.abort()` to abort in-flight requests and drop stale responses.

---

### BUG-411 — Template Active Checkbox Does Not Persist & Archive Action Missing

#### Root Cause Analysis
1. **HTML Checkbox Omission**:
   Standard HTML form submission omits unchecked checkboxes entirely from the POST payload.
2. **DTO Default Value Override**:
   `UpdateTemplateRequest.IsActive` was initialized with `= true;`. When the MVC binder found no `IsActive` in the form, it defaulted back to `true`.
3. **Controller Form Binding**:
   `TemplatesController.Update` did not explicitly check for the presence or absence of the `IsActive` key in `Request.Form`.
4. **Missing UI Archive Action & Destructive Archiving**:
   `Views/Templates/Index.cshtml` lacked an Archive action button and modal. Furthermore, `TemplateService.ArchiveTemplateAsync` previously marked all versions as `TemplateStatus.Archived`, which mutated immutable published versions.
5. **Assignment Guard Missing**:
   `TeacherFormService.AssignFormAsync` did not verify `template.IsActive`, allowing inactive/archived templates to be assigned.

#### Solution & Fixes
1. **Contract Fix**:
   In `EduScope.Contracts/Templates/TemplateContracts.cs`, changed `public bool IsActive { get; set; } = true;` to `public bool IsActive { get; set; }`.
2. **Hidden Companion Input**:
   In `Views/Templates/Index.cshtml`, added `<input type="hidden" name="IsActive" value="false" />` immediately before `#edit-template-active`.
3. **Robust Controller Parsing**:
   In `TemplatesController.Update`:
   ```csharp
   bool isActive = false;
   if (Request.Form.ContainsKey("IsActive"))
   {
       var raw = Request.Form["IsActive"].ToString();
       isActive = raw.Split(',').Any(v => string.Equals(v.Trim(), "true", StringComparison.OrdinalIgnoreCase));
   }
   ```
4. **Non-Destructive Archiving**:
   In `TemplateService.ArchiveTemplateAsync`, set `template.IsActive = false`. Preserved `ver.Status = TemplateStatus.Published` for published versions (only draft versions transition to `Archived`).
5. **Assignment Guard**:
   Added `if (!template.IsActive) throw new InvalidOperationException("Cannot assign forms using an inactive or archived template.");` in `TeacherFormService.AssignFormAsync`. Filtered `allTemplates.Where(t => t.IsActive && t.CurrentPublishedVersionId.HasValue)` in `TeacherFormsController.Index`.
6. **UI Archive Action & Confirmation Modal**:
   - Added "Archived" badge (`.tag.muted`) for templates where `!t.IsActive`.
   - Added "Archive" button with red styling to table rows for active templates.
   - Created `#modal-archive-template` with confirmation prompt and anti-forgery token delegating to `POST /templates/{id}/archive`.

---

## Verification Evidence

### Automated Test Baseline (132 Passed)
- **Unit Tests:** `EduScope.UnitTests` — **30 passed, 0 failed**.
- **Integration Tests:** `EduScope.IntegrationTests` — **102 passed, 0 failed**.
- **New Tests in `Phase4FinalHotfixTests.cs`**:
  1. `Bug410_PreviewCalculate_YesNo_SwitchingBetweenZeroAndOne_CalculatesAccurately` — **Passed**
  2. `Bug410_PreviewCalculate_RatingAndNA_NormalizesAccurately` — **Passed**
  3. `Bug411_TemplateUpdate_UncheckingActive_PersistsToDatabase_AndReactivationWorks` — **Passed**
  4. `Bug411_ArchiveTemplate_SetsIsActiveFalse_PreservesPublishedVersion_AndBlocksAssignments` — **Passed**

### Live Browser Automation (Puppeteer / Edge CDP)
Executed `docs/browser_verification_puppeteer.cjs` with request interception on running instances:
1. **BUG-411 (Deactivation & Reactivation)**:
   - Logged in as Principal (`nadia@greenfield.edu.pk`).
   - Created test template `TMP-HOT-232121`.
   - Unchecked Active checkbox -> saved -> page refreshed.
   - SQL Server verified: `IsActive = false`, UI badge rendered `Archived`.
   - Rechecked Active checkbox -> saved -> page refreshed.
   - SQL Server verified: `IsActive = true`, UI badge rendered `Active`.
2. **BUG-411 (Archive Action & Modal)**:
   - Clicked "Archive" button -> modal opened with prompt.
   - Submitted form -> page refreshed.
   - SQL Server verified: `IsActive = false`, UI badge rendered `Archived`.
3. **BUG-410 (Preview State & Request Deduplication)**:
   - Opened `/templates/10000000-0000-0000-0000-000000000001/preview` (`TMP-101`).
   - Clicked "No" on Criterion 1: Captured exactly 1 POST request. Payload: `numericScore: 0`, `stringValue: "No"`.
   - Clicked "Yes" on Criterion 1: Captured exactly 1 POST request. Payload: `numericScore: 1`, `stringValue: "Yes"`.
   - Clicked Rating 2 on Criterion 3: Captured exactly 1 POST request. Payload: `numericScore: 2`.
   - Clicked Rating 5 on Criterion 3: Captured exactly 1 POST request. Payload: `numericScore: 5`.
   - Clicked "Recalculate Scores": Captured exactly 1 POST request. Preview score updated accurately to `87.5% (Earned 14 / 16 pts)`.
