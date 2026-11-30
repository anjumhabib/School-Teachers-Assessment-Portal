# EduScope — Phase 5 Test 11 Critical Hotfix Report: Repeated Return/Resubmission Workflow, Preserved Ratings Display & Coordinator Re-editing

## 1. Executive Summary

This report documents the investigation, root causes, architectural resolutions, and comprehensive verification for the two critical defects reported during manual execution of **Phase 5 Test 11: Student Batch Assessment Execution, Review, and Approval**:

- **Defect 1 — Saved Ratings/Marks Not Displayed During Supervisory Inspection**:
  - *Symptom*: When Principal Nadia inspected Hamza Ali's resubmitted assessment (`/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=522f7305-e79b-4b32-af57-50d9ec85fb66`), rubric inputs were disabled (appropriate for supervisory review), but **none of the selected rating stars or options appeared highlighted/selected**.
- **Defect 2 — Coordinator Cannot Correct Assessment on Second Return**:
  - *Symptom*: When Principal Nadia returned Hamza Ali a second time, Coordinator Sana logged in and opened Hamza's assessment. All rating/marks fields remained disabled, and Sana was unable to correct responses or resubmit.

Both defects have been resolved end-to-end, verified via clean Debug and Release builds, a newly added automated regression test (`Scenario19`), and the complete test suite of **169 tests (44 Unit + 125 Integration, 100% Green)**. The real SQL Server database records on `Anjum-Mac` (`EduScopeDb`) remain intact.

---

## 2. Root Cause Analysis

### Defect 1: Saved Ratings Not Displayed During Supervisory Review
1. **Unparameterized Primary Instance Selection**:
   - `AssessmentExecutionService.GetTaskDetailsAsync` previously accepted only `idOrCode` and ignored `instanceId` from the query string.
   - It selected `primaryInstance` using `instances.FirstOrDefault(i => Draft || Returned) ?? instances.FirstOrDefault()`.
   - When Hamza was `Submitted` (Status 2) and Adan was `Approved` (Status 4), neither was Draft or Returned. The service defaulted to `instances.FirstOrDefault()` which was **Adan Saeed**, populating the response trees with Adan's scores rather than Hamza's.
2. **Missing Criterion Code Navigation in EF Core Eager Loading**:
   - `_context.AssessmentInstances` queried instances without including `TemplateVersion.Criteria`.
   - Consequently, `r.CriterionCode` in `AssessmentResponseDto` resolved to `string.Empty`.
   - In JavaScript, `inst.responses.find(r => r.criterionCode === cCode)` failed to find matches, leaving star ratings unselected.
3. **Premature Client DOM Scraping on Page Load**:
   - On `DOMContentLoaded`, `switchStudent` invoked `gatherPayload()` before restoring DOM values. It read blank/default values from the DOM and immediately clobbered the cached `curInst.responses` in memory.
4. **Visual Dimming in Read-Only Mode**:
   - Disabled HTML button elements lacked strong visual distinction between selected and unselected stars. When `isReadOnly = true`, `.sel` buttons were visually indistinguishable from non-selected buttons.

### Defect 2: Coordinator Cannot Correct Assessment on Second Return
1. **Obsolete Dummy Placeholder Instance Priority Collision**:
   - When the student batch plan was initially generated with `ClassSectionId = null`, an orphaned dummy instance (`Grade 8- Roster`) was created with `Status = 1 (Draft)`.
   - When Coordinator Sana loaded the task, `GetTaskDetailsAsync` found `Grade 8- Roster` in `Draft` and prioritized it over Hamza Ali's `Returned` instance, locking Hamza's actual rubric.
2. **Role Check Precedence Collision**:
   - In `Details.cshtml`, `updateUIForStudentState` checked `if (isSupervisor)` before `else if (isEvaluator)`. If a user held administrative privileges, the form was locked regardless of the evaluator assignment.
3. **State Coupling to Parent Task Occurrence**:
   - Form editability was tied to parent occurrence status rather than individual student status. When Student 1 was `Approved`, the parent occurrence status prevented student-level re-editing.
4. **In-Memory Draft Loss on Tab Switching**:
   - `saveActiveDraft()` saved drafts via API but did not sync `payload.responses` into `inst.responses` in JavaScript, wiping user edits if tabs were clicked prior to submission.

---

## 3. Implementation Details

### A. Core Application & API Architecture
1. **`IAssessmentExecutionService.cs` & `AssessmentExecutionService.cs`**:
   - Added optional `Guid? instanceId = null` parameter to `GetTaskDetailsAsync(string idOrCode, Guid? instanceId = null, CancellationToken ct = default)`.
   - Eager-loaded `TemplateVersion.Criteria` when retrieving instances to guarantee `r.CriterionCode` and `r.CriterionTitle` are populated.
   - Filtered out obsolete zero-response dummy instances (`TargetDisplayName.EndsWith("- Roster")` with 0 responses) when individual student instances exist.
   - Enhanced `primaryInstance` resolution:
     1. Prioritizes explicitly requested `instanceId`.
     2. Falls back to active `Draft` or `Returned` instance.
     3. Falls back to first available instance.
   - Added fallback lookup to `TemplateCriteria` in `MapToInstanceDtoAsync` if `TemplateVersion` is null.
2. **`TasksController.cs` (Web API)**:
   - Added `[FromQuery] Guid? instanceId` to `GET /api/v1/tasks/{id}/details`.
3. **`IEduScopeApiClient.cs` & `EduScopeApiClient.cs`**:
   - Added overload `GetTaskDetailsAsync(string id, Guid? instanceId, CancellationToken ct)` forwarding `?instanceId={instanceId}`.
4. **`TasksController.cs` (MVC Web)**:
   - Forwarded `instanceId` to API client in `Details`, `SaveDraft`, and `SubmitAssessment`.

### B. UI Presentation & JavaScript Interaction
1. **`_TaskCriterionItem.cshtml`**:
   - Ensured N/A controls render unconditionally (disabled when read-only) to maintain consistent DOM structure.
   - Rendered selected rating buttons (`.sel`) with high-contrast active styling:
     ```css
     background: var(--blue) !important; color: white !important; opacity: 1 !important; cursor: default;
     ```
   - Rendered unselected rating buttons with muted styling:
     ```css
     background: #f8fafc; color: #94a3b8; opacity: 0.6; cursor: default;
     ```
2. **`Details.cshtml`**:
   - Added `clearRating(id)` and updated `setRating(id, val)` to apply high-contrast blue/white styling with `!important`.
   - Updated `setFormEditable(isEditable)` to preserve highlighted `.sel` styling in read-only mode while dimming non-selected buttons.
   - Decoupled editability strictly per student:
     ```javascript
     var isStudentEditable = isEvaluator && (isDraft || isReturned);
     ```
   - Added `isInitialLoad` guard in `switchStudent` to prevent premature DOM overwrites.
   - Synchronized `payload.responses` into `inst.responses` on `saveActiveDraft()`.
   - Added rating range validation (1..5) in `validateForSubmission()`.

---

## 4. Automated Regression & Test Verification

### A. New Integration Regression Test
Added `Scenario19_StudentBatch_RepeatedReturnAndResubmission_PreservesRatingsAndEditability` in `Phase5AssignmentAndExecutionIntegrationTests.cs`:
1. Creates student batch assignment plan for Grade 8.
2. Coordinator Sana submits evaluations for Student 1 (Adan) and Student 2 (Hamza).
3. Principal Nadia approves Student 1.
4. Principal Nadia returns Student 2 (First Return).
5. Coordinator Sana verifies `CanExecute == true`, updates scores to 4, and resubmits.
6. Principal Nadia queries `?instanceId={s2.Id}`: verifies scores of 4 are visible (Defect 1 verification).
7. Principal Nadia returns Student 2 a SECOND time with revised comments (Defect 2 scenario).
8. Coordinator Sana queries `?instanceId={s2.Id}`: verifies `CanExecute == true`, ratings are preserved, and form is fully editable.
9. Coordinator Sana updates scores to 5 and resubmits.
10. Principal Nadia views `?instanceId={s2.Id}`: verifies score of 5 is accurately reflected.
11. Principal Nadia approves Student 2: verifies both students are `Approved` and parent task occurrence is `Approved`.

### B. Build & Test Suite Results
- **Debug Build**: `0 Errors, 0 Warnings` (Succeeded)
- **Release Build**: `0 Errors, 0 Warnings` (Succeeded)
- **Unit Tests**: 44 Passed, 0 Failed, 0 Skipped
- **Integration Tests**: 125 Passed, 0 Failed, 0 Skipped
- **Total**: **169 Passed, 0 Failed, 0 Skipped (100% Green)**

---

## 5. Live SQL Server Database State (`EduScopeDb` on `Anjum-Mac`)

Task Occurrence: `02A296C4-46E9-4741-A807-6CC34859C814` (`T-100247`):
- `C3A40761-AE7B-4953-8361-19944AB83C31` (Adan Saeed): `Status = 4 (Approved)`
- `522F7305-E79B-4B32-AF57-50D9EC85FB66` (Hamza Ali): `Status = 5 (Returned)`, `ReturnReason = 'aaaaaa'`
- `977A39B8-C5D2-43E5-9FAD-C3DC9E2448BC` (`Grade 8- Roster`): Orphan dummy placeholder safely filtered out from API and UI views.

---

## 6. Manual Verification Instructions for the User

1. **Verify Defect 2 (Coordinator Can Edit and Resubmit Returned Assessment)**:
   - Start `EduScope.Api` and `EduScope.Web` (F5 in Visual Studio).
   - Log in as **Coordinator Sana Fatima** (`sana@greenfield.edu.pk` / `Password123!`).
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814`.
   - Click **Hamza Ali** in the roster:
     - Notice Hamza is `Returned` with the return reason banner visible.
     - **Verify all rating stars and inputs are fully enabled and clickable**.
     - **Verify `💾 Save Student Draft` and `✓ Submit Student Assessment` buttons are visible**.
   - Select rating stars (e.g. 4 or 5 stars for N2 and N3), update remarks, and click **✓ Submit Student Assessment**.
   - Verify Hamza transitions to `Submitted`.
2. **Verify Defect 1 (Principal Sees Preserved Rating Stars Highlighted in Read-Only Mode)**:
   - Log in as **Principal Nadia** (`nadia@greenfield.edu.pk` / `Password123!`).
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=522f7305-e79b-4b32-af57-50d9ec85fb66` (or click Inspect on Hamza Ali in `/reviews`).
   - **Verify selected rating stars appear solid blue with white stars (`opacity: 1`)**, clearly showing Coordinator Sana's evaluated responses.
   - Verify the supervisor action bar (**✓ Approve Assessment**, **⚑ Return for Revision**) is visible.
3. **Verify Second Return or Final Approval**:
   - Principal can return Hamza again with a new reason, or click **✓ Approve Assessment** to approve Hamza.
   - Once both Adan and Hamza are approved, the parent task occurrence status transitions to `Approved`.
