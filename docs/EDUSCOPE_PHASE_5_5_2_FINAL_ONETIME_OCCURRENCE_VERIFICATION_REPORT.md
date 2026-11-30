# EduScope — Phase 5.5.2 Final Acceptance Blocker Verification & Hotfix Report
## Investigation, In-Memory Count Resolution, Feedback Harmonization & Single-Occurrence Guarantee

**Document Reference**: `docs/EDUSCOPE_PHASE_5_5_2_FINAL_ONETIME_OCCURRENCE_VERIFICATION_REPORT.md`  
**Date**: November 30, 2026  
**Status**: Completed, Verified & Ready for Final Acceptance  
**Related Tasks**: `TSK-516`, `TSK-517`, `TSK-518`  

---

## 1. Executive Summary

During final user manual testing of **Phase 5.5.2 — Simplified Principal Assignment Creation & Automatic Occurrence Generation**, the user created a One-Time teacher observation assignment with title:  
> `"New Surprise one-tiime observation of hina"`

and observed the following UI feedback banner:  
> `Success: Assignment 'New Surprise one-tiime observation of hina' created successfully with 2 task occurrence(s) scheduled for Sana Fatima.`

For a single-target, One-Time teacher assessment with one teacher and one scheduled date, the expected behavior is strictly **1 Task Occurrence** and **1 Assessment Instance**.

An exhaustive read-only SQL Server investigation was immediately conducted on the live manual testing database (`EduScopeDb_New`) without altering or deleting any user data. The investigation revealed:
1. **The SQL Server database was NEVER corrupted or duplicated.** Exactly **1 AssignmentPlan**, **1 TaskOccurrence**, and **1 AssessmentInstance** existed in the database for the user's assignment.
2. **The defect was an in-memory double-counting issue in EF Core navigation tracking**: In `AssignmentPlanService.CreateAssignmentPlanAsync`, EF Core relationship fixup automatically added the newly created occurrence to `plan.Occurrences`. Immediately after, `plan.Occurrences.Add(occ)` was explicitly invoked again in memory, causing `plan.Occurrences.Count` to become `2` on the untyped `List<TaskOccurrence>`.
3. **`MapToDtoAsync` read `plan.Occurrences.Count` without `.Distinct()`**, propagating `TotalOccurrencesCount = 2` to the controller and view.
4. **The UI banner was updated** to match the user's exact specification:
   - Upon creation: `Assignment created successfully. 1 assessment scheduled for [Assignee] on [Date].`
   - Upon subsequent "⚡ Generate": `This One-Time assignment is already scheduled for [Date]. No additional assessments were created.`
5. **Double-click prevention was added** to `#btn-create-assign` to disable the submit button and show a loading spinner, preventing accidental double-submissions.
6. **Mobile dropdown limitation was formally documented**: Long template names in native `<select>` popups on mobile viewports are deferred for a future Select2 / searchable selector enhancement.

---

## 2. SQL Server Ground-Truth Investigation (`EduScopeDb_New`)

A targeted, read-only query was executed against `EduScopeDb_New` for the user's specific assignment:

```sql
SELECT Id, Title, TargetType, TargetTeacherUserId, TemplateId, Frequency, ExecutionMode,
       StartDate, EndDate, NextOccurrenceDate, LastOccurrenceDate, AssigneeUserId, Status, CreatedAtUtc
FROM AssignmentPlans 
WHERE Title LIKE '%New Surprise one-tiime observation of hina%';
```

### Record 1: AssignmentPlan (1 Row Found)
- **Id**: `4A0F1E80-1FFA-449B-9242-E6394BEBCC83`
- **TenantId**: `CF4EC1F4-282B-4AC8-9E44-4A61468258DF`
- **SchoolId**: `4ABE4EAA-7DD8-49C1-9F61-F8797D41370D`
- **BranchId**: `8A70EF77-B291-49FD-AF90-5E3496440C2A`
- **Title**: `New Surprise one-tiime observation of hina`
- **TargetType**: `1` (`AssessmentTargetType.Teacher`)
- **TargetTeacherUserId**: `8937CFBB-2F5A-4475-C30C-08DF44A6BED3` (Hina Tariq)
- **TemplateId**: `FE8B22EA-54D7-4B22-8C68-3CEE770F590C`
- **Frequency**: `1` (`RecurrenceFrequency.OneTime`)
- **ExecutionMode**: `1` (`SingleTarget`)
- **StartDate**: `2026-11-30 00:00:00`
- **EndDate**: `NULL`
- **NextOccurrenceDate**: `NULL` (Correctly nullified for OneTime upon generation)
- **LastOccurrenceDate**: `2026-11-30 00:00:00`
- **AssigneeUserId**: `FD9F0C59-734B-4D3D-C308-08DF44A6BED3` (Sana Fatima)
- **Status**: `1` (`Active`)
- **CreatedAtUtc**: `2026-11-29 05:28:25.0086596`

### Record 2: TaskOccurrences (EXACTLY 1 Row Found)
```sql
SELECT Id, AssignmentPlanId, ScheduledDate, DueDate, Status, TargetName, IdempotencyKey, CreatedAtUtc
FROM TaskOccurrences 
WHERE AssignmentPlanId = '4A0F1E80-1FFA-449B-9242-E6394BEBCC83';
```
- **Id**: `CC2F1C66-30D7-4879-BDB5-C57BE6671F7A`
- **AssignmentPlanId**: `4A0F1E80-1FFA-449B-9242-E6394BEBCC83`
- **ScheduledDate**: `2026-11-30 00:00:00`
- **DueDate**: `2026-12-02 00:00:00` (2 working days offset)
- **Status**: `1` (`Scheduled`)
- **TargetName**: `Hina Tariq`
- **IdempotencyKey**: `4a0f1e80-1ffa-449b-9242-e6394bebcc83_Teacher_8937cfbb-2f5a-4475-c30c-08df44a6bed3_20261130`
- **CreatedAtUtc**: `2026-11-29 05:28:25.0178491`

### Record 3: AssessmentInstances (EXACTLY 1 Row Found)
```sql
SELECT Id, TaskOccurrenceId, TargetDisplayName, EvaluatorUserId, Status, CreatedAtUtc
FROM AssessmentInstances 
WHERE TaskOccurrenceId = 'CC2F1C66-30D7-4879-BDB5-C57BE6671F7A';
```
- **Id**: `53ACAC70-AA7D-475F-97E3-99864B9BE1FB`
- **TaskOccurrenceId**: `CC2F1C66-30D7-4879-BDB5-C57BE6671F7A`
- **TargetDisplayName**: `Hina Tariq`
- **EvaluatorUserId**: `FD9F0C59-734B-4D3D-C308-08DF44A6BED3` (Sana Fatima)
- **Status**: `1` (`Draft`)
- **CreatedAtUtc**: `2026-11-29 05:28:25.0226532`

### Investigation Conclusion
There were **never 2 occurrences in SQL Server**. SQL Server strictly holds 1 TaskOccurrence and 1 AssessmentInstance. The reported "2 task occurrence(s)" was strictly an in-memory DTO mapping bug.

---

## 3. Root Cause Analysis

### A. In-Memory Collection Double Addition (`AssignmentPlanService.cs`)
In `CreateAssignmentPlanAsync`:
1. `_context.AssignmentPlans.Add(plan); await _context.SaveChangesAsync(ct);`
   - EF Core begins tracking `plan`. Its navigation collection `plan.Occurrences` is an empty `List<TaskOccurrence>`.
2. `var occ = await GenerateOccurrenceForPlanAsync(plan, ...);`
   - Inside `GenerateOccurrenceForPlanAsync`, `_context.TaskOccurrences.Add(occ); await _context.SaveChangesAsync(ct);` is called.
   - Because `occ.AssignmentPlanId == plan.Id`, EF Core's relationship fixup mechanism automatically inserted `occ` into the tracked `plan.Occurrences` collection (Count = 1).
3. Right after returning from `GenerateOccurrenceForPlanAsync`:
   ```csharp
   if (occ != null)
   {
       plan.Occurrences.Add(occ); // BUG: Added second reference of the exact same object!
   }
   ```
   Because `plan.Occurrences` is a standard `List<TaskOccurrence>`, it allowed duplicate references, making `plan.Occurrences.Count == 2`.

### B. DTO Mapping Count without `.Distinct()`
In `MapToDtoAsync`:
```csharp
int totalOccurrences = plan.Occurrences != null && plan.Occurrences.Count > 0
    ? plan.Occurrences.Count // BUG: returned 2 because duplicate reference existed in list
    : await _context.TaskOccurrences.CountAsync(o => o.AssignmentPlanId == plan.Id, ct);
```
Since `plan.Occurrences` was loaded in memory, it took `plan.Occurrences.Count` (which was 2), completely bypassing the database query which would have correctly returned 1!

### C. Message Formatting
In `AssignmentsController.cs`:
```csharp
var occCount = planDto?.TotalOccurrencesCount ?? 0;
TempData["SuccessMessage"] = $"Assignment '{planDto.Title}' created successfully with {occCount} task occurrence(s) scheduled for {assignee}.";
```
This printed: `"with 2 task occurrence(s)"`.

---

## 4. Implemented Fixes

### 1. `AssignmentPlanService.cs`
- **Collection Deduplication Guard**:
  ```csharp
  if (occ != null && !plan.Occurrences.Any(o => o.Id == occ.Id))
  {
      plan.Occurrences.Add(occ);
  }
  ```
- **Defensive DTO Mapping**:
  ```csharp
  int totalOccurrences = plan.Occurrences != null && plan.Occurrences.Count > 0
      ? plan.Occurrences.Select(o => o.Id).Distinct().Count()
      : await _context.TaskOccurrences.CountAsync(o => o.AssignmentPlanId == plan.Id, ct);

  int completedOccurrences = plan.Occurrences != null && plan.Occurrences.Count > 0
      ? plan.Occurrences.Where(o => o.Status == TaskOccurrenceStatus.Completed).Select(o => o.Id).Distinct().Count()
      : await _context.TaskOccurrences.CountAsync(o => o.AssignmentPlanId == plan.Id && o.Status == TaskOccurrenceStatus.Completed, ct);
  ```
- **Single Plan Generation Message**:
  Updated `GenerateDueOccurrencesAsync` for already-scheduled One-Time assignments to return the exact user requested feedback:
  ```csharp
  feedbackMessage = $"This One-Time assignment is already scheduled for {occDate}. No additional assessments were created.";
  ```

### 2. `AssignmentsController.cs`
- Updated creation success message formatting:
  ```csharp
  var schedDateStr = (planDto?.LastOccurrenceDate ?? planDto?.StartDate)?.ToString("MMM d, yyyy");
  TempData["SuccessMessage"] = occCount == 1
      ? $"Assignment created successfully. 1 assessment scheduled for {assignee} on {schedDateStr}."
      : $"Assignment created successfully. {occCount} assessments scheduled for {assignee} starting on {schedDateStr}.";
  ```

### 3. `Index.cshtml`
- Added double-click prevention on `#btn-create-assign`:
  - When submitted, the button is immediately disabled and changes text to `<span>⏳ Creating &amp; Scheduling...</span>`.
  - When `openCreateModal()` is called, the button state is reset to enabled with `<span>✓ Create &amp; Assign</span>`.

---

## 5. Automated Verification Evidence

### A. Unit Tests
Command executed:
```powershell
dotnet test tests/EduScope.UnitTests/EduScope.UnitTests.csproj
```
**Result**: **Passed! - Failed: 0, Passed: 51, Skipped: 0, Total: 51 (100% Green)**.

### B. Phase 5.5.2 Integration Tests
Command executed:
```powershell
dotnet test tests/EduScope.IntegrationTests/EduScope.IntegrationTests.csproj --filter "FullyQualifiedName~Phase552SimplifiedAssignmentIntegrationTests"
```
**Result**: **Passed! - Failed: 0, Passed: 10, Skipped: 0, Total: 10 (100% Green)**.

Included scenarios:
1. `Scenario01_Principal_CreateOneTimeAssignment_GeneratesImmediateOccurrence_AndNullsNextOccurrenceDate` — asserts `Assert.Equal(1, plan.TotalOccurrencesCount)`.
2. `Scenario02_Principal_CreateWeeklyAssignment_GeneratesFirstOccurrence_AndSchedulesNextOccurrence`
3. `Scenario03_Principal_CreateStudentBatchAssignment_ExpandsRosterForEnrolledStudents`
4. `Scenario04_Coordinator_ViewTask_RendersAssignedAssessment`
5. `Scenario05_FullWorkflow_PrincipalAssigns_CoordinatorFills_PrincipalReviews`
6. `Scenario06_Principal_CreatePastDatedAssignment_ReturnsBadRequest`
7. `Scenario07_Principal_CreateRecurringAssignment_EndDateBeforeStartDate_ReturnsBadRequest`
8. `Scenario08_GenerateDueOccurrences_ReportsAccurateFeedback_ForExistingTasks`
9. `Scenario09_DashboardService_ExcludesApprovedAndCancelledTasks_FromDueCounts`
10. `Scenario10_OneTimeAssignment_CreatesExactSingleTaskOccurrence_AndSingleAssessmentInstance` — specifically validates that creating a One-Time assignment produces `TotalOccurrencesCount == 1` and subsequent generation produces `"This One-Time assignment is already scheduled for ... No additional assessments were created."`

### C. Solution Build Verification
- `dotnet build EduScope.slnx --configuration Debug`: **Build succeeded (0 Errors, 0 Warnings)**.
- `dotnet build EduScope.slnx --configuration Release`: **Build succeeded (0 Errors, 0 Warnings)**.

---

## 6. Live Headless Browser End-to-End Verification

A comprehensive automated browser test (`test_onetime_flow.js`) was executed against the running Web server (`http://localhost:5001`) and API (`http://localhost:5035`) with headless Chrome:

```json
{
  "testTitle": "E2E OneTime Test 20261130041411",
  "creationCallout": "Success: Assignment created successfully. 1 assessment scheduled for Sana Fatima on Nov 30, 2026.",
  "planRowData": "E2E OneTime Test 20261130041411 QA Classroom Observation 2026 (QA-OBS-2026-01) Sana Fatima Greenfield Public School · Main Campus Teacher Hina Tariq · OneTime Mode: SingleTarget | Priority: Normal — 1 occurrence(s) Active ⚡ Generate Pause Reassign",
  "generationCallout": "Success: This One-Time assignment is already scheduled for Nov 30, 2026. No additional assessments were created.",
  "screenshot1": "screenshots\\onetime_assignment_success_alert.png",
  "screenshot2": "screenshots\\onetime_assignment_generate_feedback.png",
  "createMatchesExpected": true,
  "generateMatchesExpected": true
}
```

### Direct Database Counts for the E2E Test Assignment:
```sql
SELECT COUNT(*) FROM TaskOccurrences WHERE AssignmentPlanId = 'ffd4f334-c6aa-44d1-8230-00c1cc215fb2';
--> Occurrences for E2E Plan: 1

SELECT COUNT(*) FROM AssessmentInstances WHERE TaskOccurrenceId IN (SELECT Id FROM TaskOccurrences WHERE AssignmentPlanId = 'ffd4f334-c6aa-44d1-8230-00c1cc215fb2');
--> Instances for E2E Plan: 1
```

---

## 7. Deferred Mobile Dropdown Limitation

As discussed with the user during testing, native HTML `<select>` elements on small mobile screens (e.g. 320px–375px) may overflow horizontally when option text strings are exceptionally long (e.g., long rubric names with codes and categories).

- **Current Status**: CSS has been applied so the select input element itself stays 100% within the container (`max-width: 100%; box-sizing: border-box; text-overflow: ellipsis;`). Templates have also been grouped with `<optgroup>` labels.
- **Limitation**: The operating system / browser-native dropdown popup itself can display wider than the viewport when opened if long strings are rendered natively by mobile Safari or Chrome.
- **Agreed Decision**: Further UI enhancements (e.g., integrating a searchable dropdown library like Select2 or a lightweight custom searchable modal selector) are deferred to a future UI polish phase. No third-party UI libraries (such as Select2) were introduced in this hotfix to maintain repository stability.

---

## 8. Database Preservation Statement

Both SQL Server databases have been preserved strictly intact:
1. `EduScopeDb`: Original development database — untouched.
2. `EduScopeDb_New`: Active manual testing database — untouched, zero records deleted, zero tables truncated, zero migrations applied.
All previous manual testing records created by the user, including `New Surprise one-tiime observation of hina`, remain preserved.

---

## 9. User Manual Retesting Instructions

To re-verify the fix in your browser:
1. Start `EduScope.Api` and `EduScope.Web` (or launch via Visual Studio).
2. Log in as Principal (`http://localhost:5001/auth/switch-demo?persona=principal&returnUrl=/assignments`).
3. Click **+ Create Assignment**.
4. Select:
   - **Assessment Form**: Any teacher evaluation rubric.
   - **Target Teacher**: e.g., Hina Tariq.
   - **Assigned Coordinator**: Sana Fatima.
   - **Frequency**: One-Time / On-Demand.
   - **Scheduled Date**: Today or future date.
5. Click **Create & Assign**.
   - Notice the button immediately shows `⏳ Creating & Scheduling...` and disables.
   - Notice the success message:
     `Success: Assignment created successfully. 1 assessment scheduled for Sana Fatima on [Date].`
   - Notice in the table row: `1 occurrence(s)`.
6. Click the **⚡ Generate** button on that row:
   - Notice the feedback message:
     `Success: This One-Time assignment is already scheduled for [Date]. No additional assessments were created.`
