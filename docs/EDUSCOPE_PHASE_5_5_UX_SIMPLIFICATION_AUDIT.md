# EduScope — Phase 5.5: UX Simplification and Workflow Audit

> **Document Version:** 1.0.0  
> **Date:** November 24, 2026  
> **Status:** Completed Read-Only Audit & Architectural Proposal  
> **Target Release:** EduScope v1.1 (Phase 5.5 UX Refinement)  
> **Baseline Preserved:** .NET 10 LTS, Clean Architecture, SQL Server, 169 Automated Tests (44 Unit + 125 Integration)

---

## Executive Summary

EduScope has successfully achieved full functional readiness across Phases 1 through 5, delivering robust domain modeling, multi-tenant isolation, recursive rubric scoring, recurrence engine scheduling, student-level tracking, supervisor reviews, and audit trails.

However, an end-to-end usability inspection reveals that the user interface has become overly technical, feature-dense, and fragmented for ordinary school staff. Principals and Coordinators are confronted with internal database terminology (e.g., `PerStudent`, `Hybrid Scoring`, `Idempotency Token`, `TMP-101 v1`), complex multi-column filter matrices, disconnected review pages, and unformatted print outputs.

This audit establishes a concrete, low-risk roadmap to simplify EduScope around the core **three-step operational model**:
1. **Principal Assigns** — Selects template, target, coordinator, and schedule in under 30 seconds.
2. **Coordinator Fills** — Fills out clean digital rubrics with clear questions and touch-friendly controls.
3. **Principal Reviews** — Inspects completed submissions and approves or returns with 1-click workflows.

All simplifications proposed in this document adhere strictly to the rule: **No domain logic regressions, no database schema rewrites, and no disruption of existing API contracts.**

---

## 1. Current Workflow Analysis

EduScope currently implements the end-to-end evaluation lifecycle across four primary controllers in `EduScope.Web`:

```mermaid
flowchart TD
    subgraph Step 1: Principal Assigns
        P1["Principal opens /assignments"] --> P2["Fills 15-field Modal"]
        P2 --> P3["Creates AssignmentPlan"]
        P3 --> P4["Manual Trigger or Auto: Generate Occurrences"]
        P4 --> P5["Creates TaskOccurrences & AssessmentInstances"]
    end

    subgraph Step 2: Coordinator Fills
        P5 --> C1["Coordinator opens /tasks"]
        C1 --> C2["Filters across 8 tabs & 7 columns"]
        C2 --> C3["Opens /tasks/{id} (Rubric Details)"]
        C3 --> C4["Views engine metadata (Max Pts, Weights, Modes)"]
        C4 --> C5["Fills Star Ratings, Radios, Marks, Remarks"]
        C5 --> C6["Saves Draft / Submits Assessment"]
    end

    subgraph Step 3: Principal Reviews
        C6 --> R1["Principal opens /reviews"]
        R1 --> R2["Views pending approval queue"]
        R2 --> R3["Clicks Inspect -> opens /tasks/{id}"]
        R3 --> R4["Inspects answers + Supervisor Banners"]
        R4 --> R5["Submits Approval or Returns with Reason"]
    end
```

### Key Workflow Gaps Identified

1. **Disconnected Execution between Plans and Tasks:**
   - Principals create an `AssignmentPlan`, but if recurrence generation is delayed or fails, no `TaskOccurrence` appears in the Coordinator's `/tasks` queue. Principals are confused by the distinction between an "Assignment Plan" and an "Assessment Task."
2. **Information Overload during Rubric Execution:**
   - The coordinator form displays raw scoring mechanics (`Direct`, `Derived`, `Hybrid`, `Weight: 2.0`, `Max: 5 pts`, `Criterion Key: CRIT-01`). This distracts evaluators from the actual educational indicators.
3. **Double-Handling in Review & Decision:**
   - Principals have review action buttons inside the table on `/reviews`, but also inside `/tasks/{id}` across two different banners (`callout-supervisor-review` and `callout-monitoring`).
4. **Non-Functional Printing:**
   - Clicking "Print Evaluation" executes `window.print()` with zero print-specific CSS rules. The browser renders the dark navigation sidebar, top search bar, viewport controls, and action buttons on physical paper.

---

## 2. Screen-by-Screen UX Problems & Friction Points

### 2.1 Dashboard (`/dashboard` & `/`)
* **Live vs. Static Content:**
  - `Views/Dashboard/Index.cshtml` displays static hardcoded metrics: `Assigned: 8`, `Completed: 5`, `Pending: 3`, `Overdue: 1`, and greeting *"Good morning, Nadia 👋"*.
  - It does not reflect the logged-in user's identity, active tenant/school scope, or actual database counts.
* **Navigation Duplication:**
  - Sidebar displays both "Dashboard" (`/dashboard`) and "Analytics" (`/reports`), leading to overlapping, uncoordinated views.
* **Visual Clutter:**
  - Unactionable mock charts and placeholder widgets occupy prominent screen real estate that should be dedicated to actionable alerts (e.g., "3 Assessments returned for correction", "2 Assessments pending your review today").

### 2.2 Principal Assignments (`/assignments`)
* **Excessive Input Fields:**
  - The modal (`#createPlanModal`) contains **15 distinct input controls** across 5 rows:
    1. Plan Title
    2. Template
    3. Coordinator (Assignee)
    4. Target Type (`Teacher`, `Class`, `Student`, `Facility`, `Curriculum`)
    5. Target Teacher
    6. Execution Mode (`Single` vs `PerStudent`)
    7. Grade Class
    8. Class Section
    9. Subject
    10. Recurrence Frequency (`Daily`, `Weekly`, `BiWeekly`, `Monthly`, `Termly`, `Annually`, `OneTime`)
    11. Start Date
    12. End Date
    13. Priority (`Low`, `Medium`, `High`, `Urgent`)
    14. Working Days Only (Checkbox)
    15. Instructions / Notes
* **Redundancies:**
  - `TargetType` and `ExecutionMode` are already intrinsic properties of the selected `AssessmentTemplate`. For example, `TMP-101` (Classroom Observation) is intrinsically a `Teacher` target with `Single` execution mode. Forcing the Principal to re-select these creates cognitive overhead and invalid configuration risk.
  - Mandatory manual entry of `Title`: Principals must invent titles like "Weekly Math Observation - Grade 5A" when it can easily default to `{TemplateName} — {TargetName}`.
* **Manual Generation Confusion:**
  - The prominent amber button `⚡ Generate Occurrences` causes confusion. Principals expect that clicking "Save and Assign" will immediately create the task.

### 2.3 Coordinator My Tasks (`/tasks`)
* **Filter Tab Overkill:**
  - Features **8 separate tabs**: `All`, `Due Today`, `Upcoming`, `In Progress`, `Submitted`, `Returned`, `Approved`, `Overdue`.
  - Evaluators find it difficult to locate active work versus historical records.
* **Table Column Clutter:**
  - Columns show internal IDs (`T-1001`), template versions (`TMP-101 v1`), and coordinator names (which is completely redundant when a coordinator views their own assigned tasks).
* **Unclear Call-to-Action:**
  - Instead of clear operational buttons, the table displays generic `Open` links or secondary buttons.

### 2.4 Assessment Form / Rubric Execution (`/tasks/{id}`)
* **Internal Engine Jargon:**
  - Every criterion item (`_TaskCriterionItem.cshtml`) exposes:
    ```html
    Type: Rating1To5 · Mode: Direct · Max: 5 pts · Weight: 2
    ```
    This confuses teachers and coordinators who only need to know the question and grading criteria.
* **Bulky Rating Controls:**
  - 1–5 star rating buttons are styled with heavy rectangular outlines and large padding (42px × 38px), causing unnecessary page height and vertical scrolling.
* **Duplicate Action Areas:**
  - Save/Submit buttons appear in both the sticky header bar and the bottom footer, alongside multiple warning callouts (`callout-supervisor-review`, `callout-monitoring`, `callout-returned`).
* **Student Roster Friction (PerStudent Mode):**
  - In student inspections, navigating between students requires scrolling through long tab lists without a compact progress indicator (e.g., "14 / 28 Students Evaluated").

### 2.5 Principal Reviews (`/reviews` & Review Mode on `/tasks/{id}`)
* **Fragmented Approval Flow:**
  - The review queue (`/reviews`) shows a table with `Inspect`, `Approve`, and `Return` buttons.
  - Principals typically need to view the submitted answers before approving, but clicking `Approve` on the list opens a modal without showing the rubric answers.
  - If they click `Inspect`, they are redirected to `/tasks/{id}`, where the review controls are split across top banners and footers.
* **Lack of Clear Return Feedback Loop:**
  - When returning an assessment, the return reason field is not sufficiently prominent, and coordinators struggle to find the exact supervisor comments when reopening the returned form.

### 2.6 Reports and Printing (`/reports` & Print Buttons)
* **Zero Print CSS:**
  - `site.css` contains zero `@media print` rules.
  - Printing results in page breaks inside criteria cards, broken dark navigation bars, unreadable font contrasts, and truncated tables.
* **Lack of Standard Executive Reports:**
  - School leaders cannot produce a formal 1-page PDF/printout for teacher performance evaluations or weekly branch monitoring summaries.

### 2.7 Navigation & Sidebar
* **Navigation Bloat:**
  - School Principals see up to 14 navigation links grouped into four sections: *Main*, *Academic*, *Administration*, *System*.
  - Operational tasks (Assign, Review) are mingled with setup tasks (Academic Terms, Grading Schemes, Subject Management, Tenant Settings).
* **Inconsistent Role Focus:**
  - Coordinators see navigation items that belong purely to administrative staff.

---

## 3. Concrete Simplification Recommendations

| Area | Current Reality | Simplified Target Experience | Business Value |
| :--- | :--- | :--- | :--- |
| **Principal Assignment** | 15-field complex modal; manual trigger required; duplicate inputs. | **5-field streamlined modal:**<br>1. Assessment Form<br>2. Target (Teacher/Class)<br>3. Coordinator<br>4. Schedule / Date<br>5. Optional Notes.<br>*Smart auto-defaults for Title & Mode; immediate occurrence generation.* | Reduces assignment creation time from 2.5 minutes to under 30 seconds. Zero invalid configurations. |
| **Coordinator Tasks** | 8 filter tabs; 7 table columns; internal codes (`T-1001`, `v1`). | **4 Action Buckets:**<br>1. **To Do / Due Today** (urgent)<br>2. **In Progress** (saved drafts)<br>3. **Action Needed** (returned)<br>4. **Completed** (submitted/approved).<br>*Single prominent action: "Start", "Resume", or "Correct".* | Eliminates cognitive overload; evaluators immediately see what requires action today. |
| **Assessment Rubric** | Raw metadata (`Weight: 2`, `Mode: Direct`, `Max: 5 pts`); bulky star buttons; duplicate banners. | **Clean Pedagogical Rubric:**<br>Clear question title and description.<br>Compact, touch-friendly 1–5 pills.<br>Streamlined Remarks/NA drawer.<br>Sticky bottom action bar: `[Save Draft]` `[Submit Final]`. | Fast, error-free mobile and tablet data entry during classroom walkthroughs. |
| **Principal Review** | Split between `/reviews` table modal and `/tasks/{id}` banner callouts. | **Unified Review Drawer / Header:**<br>Prominent overall score summary, score gauge, and completion stats.<br>Decisive **[Approve Assessment]** or **[Return for Correction]** with mandatory feedback prompt. | Eliminates double-handling and accelerates evaluation sign-offs. |
| **Dashboard** | Hardcoded static HTML; fake counts; duplicate analytics link. | **Action-Oriented Daily Board:**<br>Live database-driven counters scoped to active user, school, and branch.<br>Quick-launch buttons for pending tasks and pending reviews. | Immediate transparency into daily operational progress. |
| **Navigation** | 14 sidebar items mixing daily tasks with deep configuration. | **Streamlined Sidebar:**<br>**Core Operations:** Dashboard, Assignments, Review Queue, Reports.<br>**Coordinator Operations:** My Tasks, Schedule.<br>**Setup:** Collapsed under *Settings & Administration*. | Focuses staff on daily work; hides administrative clutter. |
| **Printing** | Broken browser `window.print()` rendering navigation shell. | **Official Print & PDF Stylesheet:**<br>Clean `@media print` rules.<br>Hides sidebar, header, and buttons.<br>Renders official school crest, evaluator details, score summary, responses, and signature blocks. | Replaces paper forms with executive-ready physical and digital PDF documentation. |

---

## 4. Proposed Role-Based Navigation Architecture

### 4.1 Principal & School Admin Navigation
```
├── 📊 Daily Operations
│   ├── Dashboard                (/dashboard)
│   ├── Assessment Assignments   (/assignments)
│   ├── Review & Approvals       (/reviews) [Badge: Pending Count]
│   └── Evaluation Reports       (/reports)
│
└── ⚙️ Setup & Administration (Collapsible Drawer / Sub-menu)
    ├── Academic Structure       (/academic/terms, /academic/classes)
    ├── Staff Directory          (/staff)
    ├── Student Enrollments      (/students)
    ├── Assessment Templates     (/templates)
    └── Branch Settings          (/settings)
```

### 4.2 Coordinator Navigation
```
├── 📋 My Evaluations
│   ├── My Tasks                 (/tasks) [Badge: Due/Returned Count]
│   ├── Evaluation Calendar      (/tasks/calendar)
│   └── Completed Evaluations    (/tasks/history)
│
└── 👤 My Profile & Help
    └── User Guide               (/help)
```

### 4.3 Teacher Navigation
```
├── 📝 My Observations & Forms
│   ├── Self-Reflections         (/teacher/forms)
│   └── Released Observations    (/teacher/observations)
```

---

## 5. Proposed Principal Assignment Workflow

### 5.1 Wireframe & Field Simplification

```
+--------------------------------------------------------------------------+
|  Assign New Assessment                                                [X] |
+--------------------------------------------------------------------------+
|  1. Select Assessment Form                                               |
|  [ Classroom Walkthrough & Teacher Observation (TMP-101)             v ] |
|  * Target Type automatically set to: Teacher | Mode: Single               |
|                                                                          |
|  2. Select Target Teacher                                                |
|  [ Grade 5 - Mathematics | Mr. Salman Ahmed                          v ] |
|                                                                          |
|  3. Assign To Coordinator                                                |
|  [ Mrs. Ayesha Khan (Senior Academic Coordinator)                    v ] |
|                                                                          |
|  4. Date & Frequency                                                     |
|  Date: [ 2026-11-25 ]   Frequency: [ One-Time (Immediate Task)       v ] |
|                                                                          |
|  + Advanced Options (Click to expand)                                    |
|    - Priority: [ Medium v ]                                              |
|    - Working Days Only: [X]                                              |
|    - Custom Instructions: [ Please focus on formative feedback...     ] |
+--------------------------------------------------------------------------+
|  [ Cancel ]                                       [ Create & Assign Task ]|
+--------------------------------------------------------------------------+
```

### 5.2 Technical Simplification Rules:
1. **Auto-Populated Plan Title:**
   - Default: `{TemplateName} — {TargetName}` (e.g., *"Classroom Walkthrough — Salman Ahmed"*).
   - The user does not need to type a title unless they choose to expand advanced options.
2. **Template-Driven Field Binding:**
   - When the user selects a template, JavaScript queries the template metadata:
     - If `TargetType == Teacher`, display the Teacher dropdown.
     - If `TargetType == Class` or `Student`, display Class, Section, and Student selectors.
     - `ExecutionMode` (`Single` vs `PerStudent`) is locked to the template's configuration.
3. **Automatic Immediate Generation:**
   - `CreateAssignmentPlanRequest.GenerateImmediateOccurrence` is permanently set to `true` on the frontend.
   - Upon clicking `Create & Assign Task`, `AssignmentPlanService.CreatePlanAsync` creates the plan AND immediately invokes `RecurrenceEngine` to generate the occurrence and instance.
   - The Principal sees the task immediately on their monitoring table; the Coordinator sees it in their queue.
   - The manual `⚡ Generate Occurrences` button is moved to an administrative troubleshooting menu.

---

## 6. Proposed Coordinator Task & Rubric Execution Workflow

### 6.1 Task Queue Simplification (`/tasks`)

Replace the 8 filter tabs with **4 Action Buckets**:

```
+---------------------------------------------------------------------------------------+
|  My Assessment Tasks                                              [ + Start Ad-hoc ]  |
+---------------------------------------------------------------------------------------+
|  [ (3) To Do / Today ]   [ (1) In Progress ]   [ (2) Action Needed ]   [ Completed ]  |
+---------------------------------------------------------------------------------------+
|  TARGET                   ASSESSMENT FORM            DUE DATE     STATUS      ACTION   |
|  -----------------------------------------------------------------------------------  |
|  Salman Ahmed (Grade 5)   Classroom Observation      Today        Assigned    [ Start ]|
|  Fatima Noor (Grade 3)    Classroom Observation      Tomorrow     Assigned    [ Start ]|
|  Grade 8-A Boys           Uniform & Hygiene Check    Today        Assigned    [ Start ]|
+---------------------------------------------------------------------------------------+
```

### 6.2 Rubric Execution Simplification (`/tasks/{id}`)

#### What Evaluators See (Clean Pedagogical Card):
```
+---------------------------------------------------------------------------------------+
|  1. Learning Objective & Lesson Alignment                                             |
|  The teacher clearly communicates lesson objectives and aligns activities with        |
|  curriculum milestones.                                                               |
|                                                                                       |
|  Rating:                                                                              |
|  ( 1 - Unsatisfactory )  ( 2 - Needs Imp )  ( 3 - Meets )  [ 4 - Exceeds ]  ( 5 - Out ) |
|                                                                                       |
|  [+ Add Remarks / Evidence ]                                                          |
+---------------------------------------------------------------------------------------+
```

#### What Is Hidden from Evaluators:
- `Criterion Code: CRIT-101` (hidden from view).
- `Scoring Mode: Direct / Derived / Hybrid` (handled entirely by backend).
- `Internal Weight: 2.50` (handled by backend).
- `Max Points: 5.00` (handled by backend).

#### Action Bar:
- A clean, sticky bottom bar with two primary actions:
  - `[ Save Draft ]` (saves responses via AJAX, showing a green *"Draft saved at 10:14 AM"* toast).
  - `[ Submit Final Assessment ]` (triggers client-side completeness check and final confirmation dialog).

---

## 7. Proposed Principal Review Workflow

### 7.1 Review Queue (`/reviews`)
- Filtered strictly to `Submitted` assessments awaiting supervisor sign-off.
- Shows target, coordinator, submission timestamp, calculated score percentage, and an **[ Inspect & Review ]** action.

### 7.2 Dedicated Review Experience on `/tasks/{id}`
When opened by an authorized Principal or Supervisor (`CanReview == true`), the screen presents an integrated **Supervisor Decision Panel** at the top or in a sticky sidebar:

```
+---------------------------------------------------------------------------------------+
|  SUPERVISOR REVIEW: Classroom Walkthrough - Salman Ahmed                              |
|  Evaluator: Ayesha Khan | Submitted: Nov 24, 2026 at 09:30 AM | Score: 88.5% (Exceeds)  |
+---------------------------------------------------------------------------------------+
|  Supervisor Decision:                                                                 |
|  [  Approve Assessment  ]    or    [  Return for Correction  ]                        |
|                                                                                       |
|  If returning, provide clear feedback for the coordinator:                            |
|  [ Please verify the marks for Section B (Student Engagement) as notes indicate... ] |
+---------------------------------------------------------------------------------------+
```

### 7.3 Student-Level Approvals in `PerStudent` Batches
For batch assessments (e.g., student uniform or notebook inspections):
- Provide a summary table: `[X] Select All Approved (26/28)` with individual checkboxes to return specific students who require re-evaluation, rather than returning the entire class batch.

---

## 8. Existing Printing & Reporting Capability Assessment

### 8.1 Current Implementation Audit
- **Implementation:** `Views/Reports/Index.cshtml` contains static summaries; `Views/Tasks/Details.cshtml` has a button:
  ```html
  <button type="button" class="btn btn-outline-secondary" onclick="window.print()">
      <i class="bi bi-printer me-1"></i>Print Evaluation
  </button>
  ```
- **Flaws Identified:**
  1. No `@media print` stylesheet exists in `wwwroot/css/site.css`.
  2. The dark navigation sidebar (`#sidebarMenu`) and top navbar are printed, wasting ink and corrupting page margins.
  3. Action buttons (`Save Draft`, `Submit`, `Back to Tasks`) appear on the printout.
  4. Dynamic accordion cards and collapsed criterion descriptions are cut off or omitted by default browser print renderers.
  5. There is no official school header, branch logo, evaluator signature line, or principal approval stamp.

### 8.2 Proposed Printing Strategy (Zero New Third-Party Dependencies)
Instead of adding heavy PDF libraries, implement a high-fidelity **Print CSS Framework** in `site.css`:
```css
@media print {
    /* Hide all non-printable chrome */
    .app-sidebar, .app-topbar, .btn, .breadcrumb, .toast, .alert, .modal {
        display: none !important;
    }
    
    /* Full width print canvas */
    .app-main-content, .card {
        border: none !important;
        box-shadow: none !important;
        width: 100% !important;
        margin: 0 !important;
        padding: 0 !important;
    }

    /* Print Header & Signature Footer */
    .print-header {
        display: block !important;
        border-bottom: 2px solid #000;
        margin-bottom: 20px;
    }
    .print-signatures {
        display: block !important;
        margin-top: 50px;
        page-break-inside: avoid;
    }
}
```

### 8.3 Recommended Core Report Suite

| Report Name | Frequency | Target Audience | Primary Data Rendered |
| :--- | :--- | :--- | :--- |
| **Individual Evaluation Sheet** | Ad-hoc / On-demand | Teacher, Principal | Official printable evaluation rubric with scores, remarks, supervisor notes, and signature lines. |
| **Weekly Coordinator Summary** | Weekly | Principal, Director | Table of all assessments scheduled vs. completed vs. overdue by coordinator and subject. |
| **Teacher Performance Digest** | Termly / Monthly | Principal, HR | Average scores by domain (Pedagogy, Classroom Management, Lesson Planning) over time. |
| **Blank Evaluation Rubric** | On-demand | Coordinator | Formatted blank evaluation sheet for offline / emergency paper walkthroughs. |

---

## 9. Technical Impact Analysis by File and Component

| Component / File | Current Role | Proposed Change | Breaking Risk |
| :--- | :--- | :--- | :--- |
| `EduScope.Web/Views/Assignments/Index.cshtml` | Principal assignment list and 15-field modal. | Simplify modal to 5 primary fields + collapsible advanced section. Auto-populate title. | **Low** — Same API contract (`CreateAssignmentPlanRequest`) is submitted. |
| `EduScope.Web/Views/Tasks/Index.cshtml` | Coordinator task list with 8 tabs and 7 columns. | Restructure into 4 action buckets; simplify table columns; add one-click action buttons. | **Low** — Pure Razor UI refinement consuming existing `TaskOccurrenceDto`. |
| `EduScope.Web/Views/Tasks/Details.cshtml` & `_TaskCriterionItem.cshtml` | Rubric execution and response entry. | Hide internal metadata (`Mode`, `Weight`); compact 1–5 pills; sticky action footer. | **Low** — Form input names and serialization payload remain identical. |
| `EduScope.Web/Views/Reviews/Index.cshtml` | Review table with modal approval. | Connect directly to unified review drawer; display clear return note prompts. | **Low** — Uses existing `ReviewAssessmentInstanceRequest`. |
| `EduScope.Web/Services/NavigationService.cs` | Role-based menu builder. | Group administrative items into collapsible *Administration* drawer; surface daily operations. | **Zero** — Internal C# navigation view model change. |
| `EduScope.Web/Views/Shared/_Layout.cshtml` & `site.css` | Global layout shell and styling. | Add `@media print` rules, print header template, and signature blocks. | **Zero** — Non-breaking additive CSS. |
| `EduScope.Web/Controllers/HomeController.cs` & `Views/Dashboard/Index.cshtml` | Dashboard landing page. | Connect dashboard cards to live aggregate queries (`PendingReviewsCount`, `TodayTasksCount`). | **Low** — Read-only service integration. |
| `EduScope.Application` & `EduScope.Domain` | Business logic & database models. | **NO CHANGES REQUIRED.** All contracts, scoring engines, and entities remain untouched. | **Zero** |

---

## 10. Invariants: Features & Rules That Must Remain Strictly Unchanged

1. **Scoring Engine Integrity:**
   - Recursive parent-child rubric calculations, direct/derived/hybrid modes, percentage normalization, and cycle detection in `ScoringEngine.cs` remain 100% untouched.
2. **Multi-Tenant Isolation:**
   - All EF Core Global Query Filters (`TenantId`, `SchoolId`, `BranchId`) and service-layer validations remain enforced on every read and write.
3. **Database Schema & Migrations:**
   - Zero changes to SQL Server tables, column types, foreign keys, or rowversion concurrency tokens.
4. **Idempotency & Recurrence Engine:**
   - Daily/weekly/monthly recurrence rules, idempotency tokens, and duplicate prevention in `RecurrenceEngine.cs` and `AssignmentPlanService.cs` remain intact.
5. **Authorization & Role Boundaries:**
   - Teachers cannot evaluate peers or access coordinator forms. Coordinators cannot approve their own evaluations. Principals retain exclusive approval authority.

---

## 11. Proposed Implementation Milestones & Priority

```mermaid
flowchart LR
    M1["Milestone 5.5.1:<br>Navigation & Dashboard<br>(Priority: High)"] --> M2["Milestone 5.5.2:<br>Principal Assignment<br>(Priority: High)"]
    M2 --> M3["Milestone 5.5.3:<br>Coordinator Rubric Form<br>(Priority: High)"]
    M3 --> M4["Milestone 5.5.4:<br>Principal Review Drawer<br>(Priority: Medium)"]
    M4 --> M5["Milestone 5.5.5:<br>Print CSS & Report Sheets<br>(Priority: Medium)"]
```

### Detailed Milestone Breakdown

- **Milestone 5.5.1: Navigation & Live Dashboard**
  - Streamline sidebar into *Daily Operations* vs. *Administration*.
  - Bind Dashboard counters to live database aggregates for the active tenant/branch.
  - Estimated effort: 0.5 days.

- **Milestone 5.5.2: Streamlined Principal Assignment Modal**
  - Refactor `#createPlanModal` to 5 primary fields.
  - Auto-generate plan title from template and target names.
  - Automatically set `GenerateImmediateOccurrence = true`.
  - Estimated effort: 0.5 days.

- **Milestone 5.5.3: Coordinator Task Queue & Pedagogical Rubric**
  - Reorganize `/tasks` into 4 action buckets (*To Do*, *In Progress*, *Action Needed*, *Completed*).
  - Strip engine metadata from `_TaskCriterionItem.cshtml`.
  - Implement compact 1–5 rating pills and sticky `[Save Draft]` / `[Submit]` actions.
  - Estimated effort: 1.0 day.

- **Milestone 5.5.4: Integrated Principal Review Experience**
  - Unify review inspection and decision drawer on `/tasks/{id}`.
  - Highlight returned feedback clearly when coordinator reopens task.
  - Estimated effort: 0.5 days.

- **Milestone 5.5.5: Executive Print & PDF Evaluation Styles**
  - Implement `@media print` in `site.css`.
  - Add official printable header, evaluator details, score badge, and signature sections.
  - Create printable blank rubric for offline walkthroughs.
  - Estimated effort: 0.5 days.

---

## 12. Regression Testing Requirements

To guarantee zero regressions across the 169 existing automated tests:

1. **Automated Test Suite Verification:**
   - Run `dotnet test EduScope.slnx --configuration Debug` before and after every UI change.
   - Maintain 44 passing unit tests and 125 passing integration tests against SQL Server.
2. **Form Submission Payload Invariance:**
   - Verify that client-side serialization on `/tasks/{id}` transmits the exact same `SaveAssessmentResponsesRequest` and `SubmitAssessmentInstanceRequest` payloads.
3. **Draft Restoration Verification:**
   - Verify that auto-saved draft answers reload perfectly upon page refresh, tab switching, and browser restart.
4. **State Transition Rigor:**
   - Verify that `Assigned` -> `Draft` -> `Submitted` -> `Approved` / `Returned` transitions strictly lock down input controls when read-only.
5. **Multi-Tenant Boundary Checks:**
   - Verify that simplified assignment modals do not leak teachers, classes, or coordinators across tenant or branch boundaries.

---

## 13. Risks, Dependencies, and Open Decisions

### Risks & Mitigations
* **Risk:** Simplifying the assignment modal might hide a field needed for a rare edge case.
  * *Mitigation:* Retain all advanced fields (`Priority`, `WorkingDaysOnly`, `Custom Instructions`) under a collapsed *"Advanced Options"* accordion.
* **Risk:** Coordinators might rely on seeing weights or max points.
  * *Mitigation:* Provide an optional subtle toggle or tooltip `[ℹ️ Info]` for power users while keeping default cards clean.

### Open Decisions for Product Owner
1. **Per-Student Roster View:** Should student inspections (e.g., notebook checks for 30 students) display as an expandable table grid or keep sequential student tabs with a compact selector? *(Recommendation: Compact student selector with clear completion ticks).*
2. **Default Recurrence:** Should the default frequency for new assignments be `One-Time` or `Weekly`? *(Recommendation: `One-Time` as it matches 80% of walkthrough scenarios).*
3. **Print Header Branding:** Should printouts render the EduScope platform logo or dynamically render the school's configured name and logo? *(Recommendation: Dynamic school name, branch name, and academic term).*

---
*End of Audit Report. Awaiting user review and authorization before proceeding to implementation.*
