# EduScope — Phase 5 Manual Testing Guide (Visual Studio 2026)

This document provides step-by-step instructions for testing **Phase 5: Coordinator Task Assignments, Scheduling & Academic Assessment Execution** in Visual Studio 2026.

---

## 1. Prerequisites & Startup

1. Open `EduScope.slnx` in **Visual Studio 2026**.
2. Configure Multiple Startup Projects:
   - **EduScope.Api**: Action = **Start** (Profile: `https` on `https://localhost:7055`).
   - **EduScope.Web**: Action = **Start** (Profile: `https` on `https://localhost:7172`).
3. Press **F5** or click **Start** to launch both applications.
4. The database is automatically seeded on startup with realistic Phase 5 plans, occurrences, and review items.

---

## 2. Test Personas & Credentials

| Role | Name | Email | Password | Scope |
| :--- | :--- | :--- | :--- | :--- |
| **School Principal** | Nadia Khan | `nadia@greenfield.edu.pk` | `Password123!` | Full School (Greenfield Public School) |
| **Coordinator** | Sana Fatima | `sana@greenfield.edu.pk` | `Password123!` | Greenfield Main Campus (Grade 7 English) |
| **Senior Coordinator** | Usman Khan | `usman@greenfield.edu.pk` | `Password123!` | Greenfield Main Campus (Science) |
| **Teacher** | Ayesha Malik | `ayesha.malik@greenfield.edu.pk` | `Password123!` | Grade 7-A English Teacher |

---

## 3. Test Scenarios

### Scenario 1: Coordinator Assignment Plans & Occurrence Generation (`/assignments`)

1. Open your browser and navigate to `https://localhost:7172/account/login` (or `http://localhost:5001/account/login`).
2. Log in as **Principal Nadia** (`nadia@greenfield.edu.pk` / `Password123!`).
3. In the sidebar or top navigation, click **Assignments** (`/assignments`).
4. **Verify Table**: Observe the active assignment plans table:
   - Weekly Classroom Observation
   - Monthly Student Notebook Inspection
   - Daily Lesson Plan Verification
5. **Create Assignment Plan**:
   - Click the **+ Create Assignment Plan** button.
   - Select Template: **Classroom Observation Rubric (TMP-101)**.
   - Assigned Coordinator: **Sana Fatima**.
   - Target Type: **Teacher**.
   - Frequency: **Weekly**.
   - Due Date Offset: **2 days**.
   - Click **Create Plan**.
   - *Verification*: The plan appears in the table with status `Active` and `Next Occurrence Date` calculated.
6. **Pause & Resume Workflow**:
   - Click **Pause** on an active plan.
   - *Verification*: Status immediately updates to `Paused` (yellow badge).
   - Click **Resume** on the paused plan.
   - *Verification*: Status transitions back to `Active` (green badge).
7. **Generate Due Occurrences (Multiple Clear UI Locations)**:
   - **Option A (Toolbar Button)**: Click the **⚡ Generate Occurrences** button in the top right of the `/assignments` header.
   - **Option B (Row-Level Action)**: Locate any active assignment plan in the table (e.g. *Weekly Classroom Observation*). In the **Actions** column, click the dedicated **⚡ Generate** button.
   - **Option C (Academic Planner)**: Navigate to `/calendar` and click the **⚡ Generate Occurrences** button in the planner toolbar.
   - *Verification*: The system executes the recurrence engine and displays a confirmation banner: *"Generated X due occurrence(s) successfully."* without creating duplicate tasks for existing occurrences.

---

### Scenario 2: Academic Work Planner (`/calendar`)

1. As Principal Nadia or Coordinator Sana, navigate to `https://localhost:7172/calendar` (or `http://localhost:5001/calendar`).
2. **Verify Calendar Grid & Controls**:
   - The view renders the 7-day academic horizon.
   - Scheduled task occurrences appear under their respective due dates.
   - Notice the **⚡ Generate Occurrences** button is conveniently available directly in the Planner toolbar.
3. Click on any scheduled occurrence chip.
   - *Verification*: Navigates directly to the task execution detail page (`/tasks/{id}`).

---

### Scenario 3: My Tasks Workspace & Filtering (`/tasks`)

1. Log out and log in as **Coordinator Sana Fatima** (`sana@greenfield.edu.pk` / `Password123!`).
2. Navigate to **My Tasks** (`/tasks`).
3. **Verify Filter Tabs**:
   - Click **Today**: Shows occurrences due or scheduled for today.
   - Click **Upcoming**: Shows future scheduled tasks.
   - Click **InProgress**: Shows tasks with saved drafts.
   - Click **Submitted**: Shows tasks waiting for supervisory review.
   - Click **Returned**: Shows tasks returned by supervisor for revision.
   - Click **Approved**: Shows completed, approved evaluations.
   - Click **All**: Shows the complete occurrence history.
4. **Search Filter**:
   - Type `Ayesha` in the filter search box.
   - *Verification*: Filters instantly to Ayesha Malik's observation task.

---

### Scenario 4: Academic Assessment Rubric Execution (`/tasks/{id}`)

1. As Coordinator Sana, click **Evaluate / View** on an `InProgress` or `Scheduled` task.
2. **Verify Rubric Tree & Hierarchy**:
   - The immutable published template version is rendered with arbitrary multi-level nested hierarchy.
   - **Headings & Categories**: Structural heading criteria (`ScoringMode = NoneGroup` or `ResponseType = Informational`) are rendered cleanly as section containers with title and description, with **zero** response inputs, max points, or weights displayed.
   - **Answerable Criteria**: Child criteria are indented hierarchically with type-specific inputs:
     - **Rating (1–5)**: 5 interactive star rating buttons (`1 ★` to `5 ★`).
     - **Yes / No**: Distinct Yes/No radio selectors with clear color coding.
     - **Numeric Marks**: Numeric input (`<input type="number">`) strictly bounded by the template's configured `[MinScore, MaxScore]` range.
     - **Percentage**: Bounded numeric input (`0–100%`).
     - **Choice**: Configured dropdown options.
     - **Remarks Only**: Full-width qualitative feedback textarea without numeric mark fields.
     - **N/A Option**: Configured criteria allow checking `N/A` with mandatory exclusion reason.
3. **Interactive Grading with Strict Zero Semantics**:
   - For a **Yes/No** criterion: Select **Yes** (score = 1) or **No** (score = 0).
   - For a **Rating (1–5)** criterion: Click rating button **4**.
   - For a **Numeric Marks** criterion: Enter **0** in the score field (verifying exact numeric zero preservation).
   - Notice the live local score calculation updates in real-time.
4. **Save Draft Workflow (Partial Responses Permitted)**:
   - Enter partial responses and coordinator remarks (leave other required fields blank).
   - Click **💾 Save Draft**.
   - *Verification*: A prominent green callout appears: *"Success: Draft saved successfully at [time]"*. The system permits incomplete drafts without blocking the evaluator.
   - Refresh the page (**F5**).
   - *Verification*: All entered values are fully preserved — the numeric `0` remains populated in the input field, radio buttons and ratings remain selected, and evaluator remarks are restored without data loss.
   - Modify a score or answer additional criteria and click **💾 Save Draft** again.
   - *Verification*: Draft saves smoothly a second time without error or database concurrency exceptions.
5. **Validation on Incomplete Submission**:
   - Clear one of the required criteria and click **✓ Submit Assessment**.
   - *Verification*: Submission is blocked. A prominent red callout appears at the top: *"⚠ Please resolve the following required fields before submitting"*, the invalid row is bordered in red with an inline error message, and the viewport smoothly scrolls to the first invalid criterion.
6. **Final Assessment Submission**:
   - Fill all mandatory criteria.
   - Click **✓ Submit Assessment** and confirm the submission prompt dialog.
   - *Verification*: Status badge transitions to `Submitted`, a green confirmation banner appears, and all input fields are locked in read-only mode to prevent mutation while under supervisory review.

---

### Scenario 5: Student Batch Assessment Workflow (Class Roster)

1. In **My Tasks**, open a task configured with **TargetType = Student** (e.g., *Student Notebook Inspection*).
2. **Verify Roster Tabs**:
   - Horizontal student selector bar displays enrolled students (e.g., *Ali Raza*, *Fatima Noor*, etc.).
3. **Grade Individual Students**:
   - Click student **Ali Raza**, enter scores, and click **Save Draft**.
   - Click student **Fatima Noor**, enter distinct scores.
   - Switch back to **Ali Raza**.
   - *Verification*: Ali Raza's draft values remain isolated and are not overwritten by Fatima's inputs.
4. Click **✓ Batch Submit All** or submit individual students.

---

### Scenario 6: Supervisory Review Queue (`/reviews`)

1. Log out and log in as **Principal Nadia Khan** (`nadia@greenfield.edu.pk` / `Password123!`).
2. Navigate to **Reviews** (`/reviews`).
3. **Verify Pending Queue**:
   - Observe the submitted evaluations awaiting supervisory approval.
4. **Return Workflow with Mandatory Reason**:
   - On a submitted item, click **Return**.
   - Leave the return reason blank and attempt to submit.
   - *Verification*: System requires a mandatory reason.
   - Enter reason: *"Please attach evidence photo for laboratory safety protocols."*
   - Click **Confirm Return**.
   - *Verification*: Item disappears from pending queue; status transitions to `Returned`.
5. **Approve Workflow**:
   - On another submitted item, click **Approve**.
   - Enter optional commendation remarks (e.g., *"Commendable classroom management."*).
   - Click **Confirm Approval**.
   - *Verification*: Item transitions to `Approved`; scores are locked and published to school reporting.
6. **No Self-Approval Enforcement**:
   - Log in as Coordinator Sana Fatima.
   - Attempt to approve an evaluation that Sana herself submitted.
   - *Verification*: Action is forbidden (HTTP 403 / UI disabled). Supervisors cannot approve their own evaluations.

---

### Scenario 5: Principal Supervisory Monitoring Mode & Independent Weekly Occurrence Approval

1. **Principal Views Coordinator Task in Monitoring Mode**:
   - Log in as **Principal Nadia** (`nadia@greenfield.edu.pk` / `Password123!`).
   - Navigate to `/tasks?tab=all`.
   - Click on an active `Scheduled` or `In Progress` task assigned to **Coordinator Sana Fatima** (e.g. `T-1006`).
   - *Verification*:
     - A blue banner displays: *"👁 Supervisory Monitoring Mode: You are viewing this assessment in monitoring mode as an authorized supervisor. Direct response scoring and submission are reserved for the assigned evaluator: Sana Fatima."*
     - The **Save Draft** and **Submit Assessment** buttons are completely omitted from the page header.
     - Rubric inputs are rendered read-only / disabled.
   - Log out Principal Nadia.

2. **Coordinator Executes & Submits**:
   - Log in as **Coordinator Sana Fatima** (`sana@greenfield.edu.pk` / `Password123!`).
   - Navigate to the same task `/tasks/T-1006`.
   - *Verification*: No supervisory monitoring warning appears; **Save Draft** and **Submit Assessment** buttons are visible and active.
   - Fill responses, click **Save Draft** (verifying draft saved alert), then click **Submit Assessment**. Confirm the prompt.
   - *Verification*: Task status transitions to `Submitted`.
   - Log out Sana Fatima.

3. **Principal Returns Task in Reviews Queue**:
   - Log in as **Principal Nadia**.
   - Navigate to **Reviews** (`/reviews`).
   - Locate the submitted assessment in the table.
   - Click **Return**, enter revision comments, and confirm.
   - *Verification*: Status transitions to `Returned`.
   - Log out Nadia.

4. **Coordinator Resubmits Returned Task**:
   - Log in as **Coordinator Sana**.
   - Open the task under `/tasks?tab=returned`.
   - Verify return feedback is displayed in the callout.
   - Revise remarks and click **Submit Assessment**.
   - Log out Sana.

5. **Independent Weekly Approval**:
   - Log in as **Principal Nadia**.
   - Open `/reviews`, locate the resubmitted assessment, and click **Approve**.
   - Enter approval remarks and confirm.
   - *Verification*: Week 1 assessment transitions to `Approved`. Subsequent occurrences (Week 2, Week 3) remain in `Scheduled` status, completely independent.

6. **Zero-Access Teacher Isolation**:
   - Log in as **Teacher Ayesha Malik** (`ayesha.malik@greenfield.edu.pk` / `Password123!`).
   - Attempt to open Coordinator Sana's evaluation task directly via URL (e.g. `/tasks/T-1006`).
   - *Verification*: Access is denied (HTTP 404 Not Found), preventing teachers from viewing coordinator observation rubrics.

### Scenario 7: Student Batch Assessment Execution, Coordinator Reassignment & Roster Expansion (Test 11)

1. **Occurrence Generation Feedback & Clarity**:
   - Log in as **Principal Nadia** (`nadia@greenfield.edu.pk` / `Password123!`).
   - Navigate to **Assignments** (`/assignments`).
   - Click the **⚡ Generate Occurrences** button.
   - *Verification*: If all active plans already have occurrences generated for the current scheduling horizon, the system displays a clear, informative message confirming that all occurrences are up to date (rather than confusing zero-skipped technical diagnostics).

2. **Coordinator Reassignment Workflow**:
   - On the `/assignments` page, locate an active assignment plan (e.g. *Class8 Student Notebook Inspection*).
   - In the Actions column, click the **Reassign** button.
   - In the modal dialog:
     - Notice the **New Coordinator** dropdown contains valid options (e.g. *Usman Khan (Coordinator)*) without GUID binding errors.
     - Select **Usman Khan**.
     - Enter Handover Note: *"Reassigning to Usman for specialized student notebook review."*
     - Click **Confirm Reassign**.
   - *Verification*: The plan updates successfully without throwing `New coordinator '00000000-0000-0000-0000-000000000000' was not found`. In the table, the assigned coordinator is updated to Usman Khan. Scheduled occurrences reflect the new coordinator.

3. **Student Batch Roster Rendering**:
   - Log in as the assigned Coordinator (**Sana Fatima** or **Usman Khan**).
   - Open the student batch assessment task (e.g. `/tasks/T-100247` or click from `/tasks`).
   - *Verification*:
     - The **Student Assessments Roster** card is prominently rendered at the top of the workspace.
     - Individual student tab buttons are visible for each active enrolled student (e.g., `Adan Saeed (Roll: 12345)` and `Hamza Ali (Roll: 07-023)`).
     - Each student button displays their name, roll number, and individual status badge (`Draft`, `Submitted`, `Approved`, `Returned`).
     - The rubric header clearly indicates the student currently selected: `Evaluation Criteria & Rubric: Adan Saeed (Roll: 12345)`.

4. **Independent Student Draft Autosaving & Isolation**:
   - Select **Adan Saeed**.
   - Enter responses in the rubric and type in Coordinator Evaluator Remarks: *"Draft notes for Adan Saeed."*
   - Click **💾 Save Student Draft**.
   - *Verification*: A green alert confirms the draft was saved for Adan Saeed. Adan's tab tag indicates `Draft`.
   - Now click **Hamza Ali** in the student roster.
   - *Verification*:
     - The rubric header updates to `Evaluation Criteria & Rubric: Hamza Ali (Roll: 07-023)`.
     - The rubric inputs and remarks are clean and isolated (Adan's remarks are NOT shown in Hamza's form).
   - Enter distinct responses for Hamza Ali and type remarks: *"Draft notes for Hamza Ali."*
   - Click **💾 Save Student Draft**.
   - Now click back to **Adan Saeed**.
   - *Verification*: Adan's previously entered responses and remarks (*"Draft notes for Adan Saeed."*) are immediately restored without loss or cross-contamination.

5. **Individual Student Submission & Status Progression**:
   - Select **Adan Saeed**, ensure all mandatory criteria are answered, and click **✓ Submit Assessment**. Confirm the prompt.
   - *Verification*:
     - Adan Saeed's individual status badge turns purple (`Submitted`).
     - Hamza Ali's badge remains amber (`Draft`).
     - The overall task occurrence status updates to `InProgress` (or partially submitted).
     - Adan's form controls are locked in read-only mode, while Hamza's form controls remain editable.

---

### Scenario 8: Student Batch Review, Approval, Return & Resubmission Workflow (Test 11 Completion)

1. **Locate Student Batch Submissions in Review Queue**:
   - Log in as **Principal Nadia** (`nadia@greenfield.edu.pk` / `Password123!`).
   - Navigate to **Reviews** (`/reviews`) from the left sidebar navigation.
   - Notice the top instant search toolbar and filter tabs:
     - Type `Notebook` or `Adan` in the search box; notice rows filter instantly.
     - Click the **Students** filter tab to isolate student evaluations.
   - *Verification*:
     - The table prominently displays **Task Title**: `Class8 Student Notebook Inspection` with subtitle `Student Notebook Inspection (TMP-102)`.
     - Target column clearly displays `Student Adan Saeed (Roll: 12345)` and `Grade 8 · English`.
     - Target column clearly displays `Student Hamza Ali (Roll: 07-023)` and `Grade 8 · English`.
     - Each student row provides three distinct action buttons: **Inspect**, **Approve**, and **Return**.

2. **Inspect Student Rubric & Direct Supervisor Approval**:
   - On the row for **Adan Saeed**, click the **Inspect** button.
   - *Verification*:
     - The page navigates to `/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=c3a40761-ae7b-4953-8361-19944ab83c31`.
     - **Adan Saeed** is automatically selected as the active tab in the student roster.
     - A purple callout banner displays: *"⏳ Ready for Supervisory Review & Approval: Evaluation for Adan Saeed has been submitted by Sana Fatima and is ready for your quality review."* with **⚑ Return for Revision** and **✓ Approve Evaluation** buttons.
     - The header action bar provides **✓ Approve Assessment** and **⚑ Return for Revision** buttons.
     - Rubric controls are read-only in supervisory monitoring mode.
   - Click the header button **✓ Approve Assessment**.
   - In the modal dialog, optionally enter supervisor endorsement remarks (e.g. *"Adan's notebook presentation is commended."*) and click **Confirm & Approve**.
   - *Verification*:
     - Success alert confirms approval.
     - Adan Saeed's status badge turns green (`Approved`).
     - A green banner displays: *"✓ Assessment Approved & Finalized"*.
     - Supervisor action buttons are hidden for Adan Saeed.

3. **Switch to Second Student & Return for Revision**:
   - While still on `/tasks/...`, click **Hamza Ali** in the student roster bar.
   - *Verification*:
     - The rubric header updates to `Evaluation Criteria & Rubric: Hamza Ali (Roll: 07-023)`.
     - Status tag indicates `Submitted`.
     - The supervisor review callout and header action buttons (**✓ Approve Assessment**, **⚑ Return for Revision**) immediately appear for Hamza Ali!
   - Click **⚑ Return for Revision**.
   - In the modal dialog:
     - Leave the reason blank and attempt to submit — notice reason is required.
     - Enter return reason: *"Please verify index page completeness and handwriting evaluation per branch policy."*
     - Click **Return for Revision**.
   - *Verification*:
     - Success alert confirms return.
     - Hamza Ali's status badge turns red (`Returned`).
     - A red banner displays: *"⚑ Returned for Revision by Supervisor. Reason: Please verify index page completeness..."*.
     - The overall parent task status updates to `Returned`.
   - Now click back to **Adan Saeed** in the student roster.
   - *Verification*: Adan Saeed is STILL `Approved`! Returning Hamza has zero impact on Adan's approved status.
   - Log out Principal Nadia.

4. **Coordinator Revises & Resubmits Returned Student**:
   - Log in as **Coordinator Sana Fatima** (`sana@greenfield.edu.pk` / `Password123!`).
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814`.
   - Click **Adan Saeed**:
     - *Verification*: Adan is `Approved`. Rubric inputs and Save/Submit buttons are hidden.
   - Click **Hamza Ali**:
     - *Verification*:
       - Hamza is `Returned`. The supervisor's return reason is clearly visible.
       - Rubric inputs and remarks textarea are **ENABLED**.
       - **💾 Save Student Draft** and **✓ Submit Student Assessment** buttons are **VISIBLE**.
   - Update remarks: *"Index page re-verified and marks adjusted per supervisor feedback."*
   - Update criteria ratings/scores (e.g., select rating stars for criteria N2 and N3).
   - Click **✓ Submit Student Assessment**. Confirm the dialog.
   - *Verification*: Hamza Ali transitions to `Submitted`.
   - Log out Sana Fatima.

5. **Principal Repeated Inspection, Defect 1 Verification & Second Return**:
   - Log in as **Principal Nadia**.
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=522f7305-e79b-4b32-af57-50d9ec85fb66` (or click Inspect on Hamza Ali in `/reviews`).
   - *Verification (Defect 1 Fixed)*:
     - Form is in read-only supervisory review mode.
     - **All saved ratings/marks are visibly highlighted**: Selected star buttons (`.sel`) appear in solid blue with white stars (`opacity: 1 !important`), clearly displaying Coordinator Sana's evaluated responses.
     - Criteria responses for Hamza Ali are accurately shown (not contaminated by Adan Saeed).
   - Click **⚑ Return for Revision** to return Hamza a second time.
   - Enter reason: *"Second revision needed: please adjust presentation score per rubric guidelines."*
   - Click **Return for Revision**.
   - *Verification*: Hamza Ali status updates to `Returned`. Adan Saeed remains `Approved`.
   - Log out Principal Nadia.

6. **Coordinator Repeated Correction & Resubmission (Defect 2 Verification)**:
   - Log in as **Coordinator Sana Fatima**.
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814?instanceId=522f7305-e79b-4b32-af57-50d9ec85fb66`.
   - *Verification (Defect 2 Fixed)*:
     - Hamza Ali's assessment is **FULLY EDITABLE**.
     - The return reason banner is clearly displayed.
     - Rating stars, inputs, and textareas are active and clickable.
     - Previously saved responses are loaded and preserved.
     - **💾 Save Student Draft** and **✓ Submit Student Assessment** buttons are visible and active.
   - Coordinator adjusts scores/ratings and clicks **✓ Submit Student Assessment**.
   - *Verification*: Hamza Ali transitions to `Submitted`.
   - Log out Sana Fatima.

7. **Principal Final Approval & Occurrence Finalization**:
   - Log in as **Principal Nadia**.
   - Navigate to **Reviews** (`/reviews`).
   - *Verification*:
     - **Hamza Ali** appears in the review queue awaiting review.
     - **Adan Saeed** does NOT appear in the review queue (already approved).
   - In Hamza Ali's row, click **Approve** (or click Inspect and click **✓ Approve Assessment** on the detail page).
   - Enter remarks: *"Corrections verified and accepted."* and click **Confirm & Approve**.
   - Open `/tasks/02a296c4-46e9-4741-a807-6cc34859c814`.
   - *Verification*:
     - Both students (`Adan Saeed` and `Hamza Ali`) display status `Approved`.
     - The parent task occurrence displays status `Approved`.
     - The evaluation is complete and finalized.

---

## 4. Automated Verification Commands

In Developer PowerShell or terminal:

```powershell
# Run all Phase 5 Unit Tests (Recurrence, Scoring Engine, Working Days)
dotnet test tests/EduScope.UnitTests --filter Phase5RecurrenceAndScoringUnitTests

# Run all Phase 5 Integration Tests against SQL Server
dotnet test tests/EduScope.IntegrationTests --filter Phase5AssignmentAndExecutionIntegrationTests

# Run Complete Solution Test Suite (169 Tests: 44 Unit + 125 Integration)
dotnet test EduScope.slnx --configuration Debug --no-build

# Run Live Multi-User Headless Browser Verification (Authorization & Supervisory Mode)
node docs/phase5_multiuser_browser_verification.cjs

# Run Live Headless Browser Verification for Test 11 Part 1 (Student Batch & Reassignment)
node docs/phase5_test11_browser_verification.cjs

# Run Live Headless Browser Verification for Test 11 Part 2 (Full Review, Approval & Return Lifecycle)
node docs/phase5_test11_review_browser_verification.cjs
```
