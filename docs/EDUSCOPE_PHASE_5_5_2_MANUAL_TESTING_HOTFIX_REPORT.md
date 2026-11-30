# EduScope — Phase 5.5.2 Manual Testing Findings & Hotfix Engineering Report

**Date**: November 29, 2026  
**Status**: Completed & Verified  
**Milestone**: Phase 5.5.2 — Simplified Principal Assignment Creation & Automatic Occurrence Generation Hotfix  
**Target Database**: `EduScopeDb_New` (Preserved intact for manual acceptance testing)  
**Verification Baseline**: 51 Unit Tests (100% Green) + 9 Phase 5.5.2 Integration Tests (100% Green), Debug & Release builds: 0 warnings, 0 errors.

---

## 1. Executive Summary

During manual testing of Phase 5.5.2 (Simplified Principal Assignment Creation & Automatic Occurrence Generation), six observations were identified regarding date defaults, past-dated assignments, occurrence generation feedback, due days calculation, mobile dropdown overflow, and dashboard task counting.

All six issues have been systematically resolved and verified end-to-end:
1. **Issue 1 (Scheduled Date Defaults to Yesterday)**: Fixed the UTC vs. local school time zone disparity (`Pakistan Standard Time`, UTC+5) by introducing `SchoolDateTimeHelper`. Both server and client default to the active school's local date (`2026-11-29`), resolving the early morning date slip.
2. **Issue 2 (Past-Dated Assignments)**: Enforced strict validation preventing ordinary Principals from creating past-dated assignments (`StartDate < SchoolLocalDate`) across client-side datepicker (`min` attribute + JavaScript guard) and server-side Application/API layers (`InvalidOperationException` -> HTTP 400 Bad Request).
3. **Issue 3 (Misleading Generate Occurrences Feedback)**: Enhanced `AssignmentPlanService.GenerateDueOccurrencesAsync` and `AssignmentsController.GenerateDue` to accurately report one-time assignments already generated, existing up-to-date recurring tasks, and newly created tasks.
4. **Issue 4 (Due Days Offset Clarification & Live Preview)**: Clarified that due dates offset by **working days** (skipping weekends and school holidays). Updated the UI label to `"Due After (Working Days)"` with explanatory subtitle, and added dynamic live preview: `Scheduled: Dec 1, 2026 · Due: Dec 3, 2026 (2 working days)`.
5. **Issue 5 (Mobile Template Dropdown Overflow & Template Grouping)**: Resolved select element overflow on 320px viewports with `optgroup` separation between standard assessment rubrics and development/testing rubrics, and added responsive container wrapping.
6. **Issue 6 (Approved Assessment Still Appears in Dashboard Due Count)**: Corrected `DashboardService` and `AssessmentExecutionService` queries so that approved, cancelled, and under-review tasks are excluded from Coordinator `dueTodayCount` and `activeTasks`, and excluded from Principal `overdueTasksCount`.

---

## 2. Detailed Technical Root Causes & Resolutions

### Issue 1 — Scheduled Date Defaults to Yesterday
- **Root Cause**:
  `Index.cshtml` defaulted date inputs using `DateTime.UtcNow.ToString("yyyy-MM-dd")`.
  Schools operate in Pakistan (`Pakistan Standard Time`, UTC+5). Between 12:00 AM and 5:00 AM PKT, UTC is in the previous day (e.g., at 2:00 AM PKT on Nov 29, UTC is 9:00 PM on Nov 28). This caused the form to display yesterday's date.
- **Resolution**:
  - Implemented `SchoolDateTimeHelper.cs` in `EduScope.Application.Common.Helpers`:
    - `ResolveTimeZone(string? timeZoneId)`: Resilient resolution of Windows `"Pakistan Standard Time"` and cross-platform IANA `"Asia/Karachi"`, with UTC+5 fallback.
    - `GetLocalToday(string? timeZoneId)`: Converts `DateTime.UtcNow` to school local time and returns `localNow.Date`.
  - In `AssignmentsController.Index`: Passed `ViewBag.SchoolTodayDate = SchoolDateTimeHelper.GetLocalToday().ToString("yyyy-MM-dd")`.
  - In `Index.cshtml`: Defaulted `#plan-start-date` value and `min` attribute to `ViewBag.SchoolTodayDate`.

### Issue 2 — Past-Dated Assignments
- **Root Cause**:
  `CreateAssignmentPlanRequest` accepted any `DateTime` for `StartDate` without comparing against the school's active local calendar date.
- **Resolution**:
  - **Server-Side Validation**:
    In `AssignmentPlanService.CreateAssignmentPlanAsync`:
    ```csharp
    var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId, ct);
    var localToday = SchoolDateTimeHelper.GetLocalToday(branch?.TimeZoneId);

    if (request.StartDate.Date < localToday)
    {
        throw new InvalidOperationException("The scheduled date cannot be in the past. Please select today or a future date.");
    }

    if (request.EndDate.HasValue && request.EndDate.Value.Date < request.StartDate.Date)
    {
        throw new InvalidOperationException("The recurrence end date cannot be earlier than the start date.");
    }
    ```
    Returns `HTTP 400 Bad Request` via `AssessmentAssignmentsController`.
  - **Client-Side Validation**:
    - HTML: `min="@schoolTodayDate"` on `#plan-start-date` and dynamic `min` attribute update on `#plan-end-date`.
    - JavaScript: Form submission event listener intercepts submission if `StartDate < minDate` or `EndDate < StartDate`, alerts the user, and focuses the field.

### Issue 3 — Misleading Occurrence Generation Feedback
- **Root Cause**:
  When a One-Time assignment was created with immediate occurrence generation, its task occurrence was immediately produced and `NextOccurrenceDate` became `null`. When clicking "⚡ Generate Occurrences", the method evaluated the plan, found no next occurrences within horizon, and emitted generic text `"All scheduled occurrences are up-to-date (0 new generated)"`.
- **Resolution**:
  - In `AssignmentPlanService.GenerateDueOccurrencesAsync`:
    - Tracks `oneTimeAlreadyGeneratedCount` for one-time plans that already have a generated occurrence.
    - Tailors the feedback message:
      - Single Plan: `"This One-Time assignment already has its task occurrence generated (Scheduled for {date}). No duplicate occurrences are created."`
      - Bulk: `"Evaluated {n} plan(s): All occurrences are up-to-date ({k} one-time task(s) already generated, remaining recurring plan(s) up-to-date through {horizon})."`
  - In `AssignmentsController.GenerateDue`: Surfaced `response.Data.Message` directly in `TempData["SuccessMessage"]`.

### Issue 4 — Due Days Offset Clarification & Live Preview
- **Behavior Clarified**:
  `TaskRecurrenceService.CalculateDueDate` deliberately adds **working days** only, skipping Saturday and Sunday:
  - Tuesday Dec 1, 2026 + 2 working days = Thursday Dec 3, 2026.
  - Friday Dec 4, 2026 + 2 working days = Tuesday Dec 8, 2026 (skips Sat & Sun).
- **Resolution**:
  - Updated field label in modal: `Due After (Working Days)`.
  - Added subtitle: `(Skips weekends & school holidays)`.
  - Added live preview container `#due-date-preview`:
    `⚡ Due Date Preview: Scheduled: Dec 1, 2026 · Due: Dec 3, 2026 (2 working days)`.
  - Added JavaScript `calculateWorkingDays(startDateStr, offsetDays)` updating preview in real-time on input.

### Issue 5 — Mobile Template Dropdown Overflow & Template Grouping
- **Root Cause**:
  Long assessment template names (over 60 characters) inside modal select on 320px viewport caused container clipping. In addition, development and technical test rubrics (`TMP-TEST%`) cluttered the selector.
- **Resolution**:
  - Grouped templates in `Index.cshtml`:
    - `<optgroup label="Assessment Rubrics & Standard Forms">`: Standard production rubrics.
    - `<optgroup label="Development & Testing Rubrics">`: System/test rubrics.
  - Added responsive CSS wrapper around select: `max-width: 100%; min-width: 0; overflow: hidden;` with `text-overflow: ellipsis`.
  - Added mobile modal responsive rule in `site.css`:
    ```css
    @media(max-width: 480px) {
      .modal-backdrop { padding: 8px !important; }
      .modal.card { padding: 14px !important; width: 100% !important; max-width: 100% !important; box-sizing: border-box !important; }
      .modal select, .modal input, .modal textarea { font-size: 13px !important; max-width: 100% !important; box-sizing: border-box !important; }
    }
    ```
  - Modal width on 320px screen is verified at 304px (100% of visible container without horizontal scroll).

### Issue 6 — Approved Assessment Still Appears in Dashboard Due Count & Tasks Tab
- **Root Cause**:
  In `DashboardService.cs`, `dueTodayCount` and `activeTasks` queried `Status != Approved && Status != Cancelled`, thereby including `Submitted` and `UnderReview` tasks.
  In `AssessmentExecutionService.cs`, `case "today"` had `query.Where(t => t.ScheduledDate.Date == today)`, which did not filter out `Approved` tasks.
- **Resolution**:
  - In `DashboardService.cs`:
    - Coordinator `dueTodayCount`: Only counts actionable tasks due today (`Status == Scheduled || Status == InProgress || Status == Returned`).
    - Coordinator `activeTasks`: Only lists actionable tasks (`Scheduled`, `InProgress`, `Returned`), excluding `Approved`, `Cancelled`, `Submitted`, and `UnderReview`.
    - Principal `overdueTasksCount`: Only counts unsubmitted/unapproved tasks whose due date has passed (`Status != Approved && Status != Cancelled && Status != Submitted && Status != UnderReview`).
  - In `AssessmentExecutionService.cs`:
    - `case "today"`: `(t.ScheduledDate.Date == today || t.DueDate.Date == today) && t.Status != TaskOccurrenceStatus.Approved && t.Status != TaskOccurrenceStatus.Cancelled`.

---

## 3. Automated Verification Results

### A. Build Verification
- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` — **0 Warning(s), 0 Error(s)**
- **Release Build**: `dotnet build EduScope.slnx --configuration Release` — **0 Warning(s), 0 Error(s)**

### B. Unit Tests (EduScope.UnitTests)
- **Suite**: `Phase552HotfixUnitTests.cs` + complete unit suite
- **Result**: **51 / 51 Passed (100% Green)**
- **Duration**: 372 ms

### C. Integration Tests (EduScope.IntegrationTests)
- **Suite**: `Phase552SimplifiedAssignmentIntegrationTests.cs` (9 Scenarios)
  - `Scenario01`: Principal Create One-Time Assignment generates immediate occurrence and nulls next occurrence date.
  - `Scenario02`: Principal Create Future-Dated One-Time Assignment schedules without immediate occurrence.
  - `Scenario03`: Principal Create Weekly Recurring Assignment generates first occurrence and advances next date.
  - `Scenario04`: Teacher cannot create assignment (403 Forbidden).
  - `Scenario05`: Generate due occurrences skips already generated one-time occurrence.
  - `Scenario06`: Create assignment with past start date returns 400 Bad Request.
  - `Scenario07`: Create assignment with end date earlier than start date returns 400 Bad Request.
  - `Scenario08`: Generate due occurrences feedback accurately reports one-time status.
  - `Scenario09`: Coordinator dashboard excludes approved tasks from active list.
- **Result**: **9 / 9 Passed (100% Green)**

### D. Multi-Viewport Browser Verification
Tested with automated Chrome Puppeteer verification across 7 viewports:
- **320px**: Modal width 304px, zero horizontal overflow (`modalOverflow: false`, `modalScrollsH: false`, `templateOverflow: false`).
- **360px**: Modal width 344px, zero horizontal overflow.
- **375px**: Modal width 359px, zero horizontal overflow.
- **390px**: Modal width 374px, zero horizontal overflow.
- **430px**: Modal width 414px, zero horizontal overflow.
- **768px**: Modal width 680px, zero horizontal overflow.
- **1280px**: Modal width 680px, centered, zero horizontal overflow.

Saved verification screenshots:
- `screenshots/phase552_modal_320px.png`
- `screenshots/phase552_modal_1280px.png`

---

## 4. Database Integrity & Preservation

As mandated by repository rules:
- **`EduScopeDb`**: Preserved untouched.
- **`EduScopeDb_New`**: Record counts verified via `sqlcmd`:
  - `AssignmentPlans`: 31
  - `TaskOccurrences`: 63
  - `AssessmentInstances`: 325
  - `TeacherForms`: 0
- Zero records truncated, deleted, or reseeded.

---

## 5. Next Actions

- Phase 5.5.2 hotfixes are complete and fully verified.
- **Milestones 5.5.3, 5.5.4, 5.5.5, and Phase 6 remain strictly paused.**
- Ready for final user manual re-verification on `EduScopeDb_New`.
