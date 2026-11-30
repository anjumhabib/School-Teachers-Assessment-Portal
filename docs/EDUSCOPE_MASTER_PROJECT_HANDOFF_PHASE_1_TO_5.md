# EduScope — Master Project Handoff (Phases 1–5 Complete)

> **Document Type**: Authoritative Technical Project Handoff & Knowledge Base  
> **Repository**: EduScope School Assessment Portal  
> **Status**: **Phase 5 Officially Accepted & Closed** | **Phase 6 Strictly Paused**  
> **Current Date**: November 24, 2026  
> **Target Audience**: AI Agents & Engineers starting a new conversation session

---

## Table of Contents

1. [Section A — Project Overview](#section-a--project-overview)
2. [Section B — Solution Architecture](#section-b--solution-architecture)
3. [Section C — Development Environment](#section-c--development-environment)
4. [Section D — Database Architecture](#section-d--database-architecture)
5. [Section E — Database Environments and Safety](#section-e--database-environments-and-safety)
6. [Section F — Phase-by-Phase Implementation History](#section-f--phase-by-phase-implementation-history)
7. [Section G — Detailed Phase 5 Functional Architecture](#section-g--detailed-phase-5-functional-architecture)
8. [Section H — Phase 5 Test 11: Complete History](#section-h--phase-5-test-11-complete-history)
9. [Section I — Current Testing Status](#section-i--current-testing-status)
10. [Section J — Known Issues and Technical Debt](#section-j--known-issues-and-technical-debt)
11. [Section K — Project Development Rules](#section-k--project-development-rules)
12. [Section L — Next Development Phase (Phase 6 Preview)](#section-l--next-development-phase-phase-6-preview)
13. [Section M — New Conversation Startup Instructions](#section-m--new-conversation-startup-instructions)

---

## Section A — Project Overview

### 1. Business Purpose
**EduScope** is a high-performance, multi-tenant academic quality assessment and school evaluation portal built for educational organizations, multi-campus school systems, principals, academic coordinators, teachers, and students. It replaces fragmented paper evaluation rubrics, spreadsheets, and disconnected inspection forms with a unified, role-governed digital assessment engine.

### 2. Primary Capabilities
- **Hierarchical Tenancy & SaaS Scoping**: Structured SaaS model (`Platform AppAdmin -> Organization/Tenant -> School -> Campus/Branch -> Academic Sessions -> Classes/Sections/Subjects -> Students & Staff`).
- **Dynamic Assessment Rubric Builder**: Infinite-depth criteria trees supporting structural categories, direct scores, derived calculations, and hybrid aggregations with weight redistribution and cycle detection.
- **Academic Recurrence & Scheduling Engine**: Deterministic recurrence generator (One-Time, Daily working days, Weekly, Monthly, Quarterly) with idempotency hashing, auto-generation, and due offset calculation.
- **Dual Execution Models**:
  - *SingleTarget*: Teacher classroom observations, staff evaluations, facility audits.
  - *PerStudent / Batch*: Student notebook checks, homework grading, student oral evaluations with dynamic class/grade roster expansion.
- **Role-Governed Lifecycle & Separation of Concerns**: Strict division between Evaluator actions (saving drafts, rating criteria, submitting assessments) and Supervisory actions (monitoring, reviewing, approving, returning with mandatory feedback).
- **Teacher Self-Declarations vs. Coordinator Evaluations**: Dedicated Teacher Form workflows separate from supervisory coordinator evaluations.

### 3. Technology Stack & Runtime Standards
- **Platform & Runtime**: **.NET 10 LTS (`net10.0`)** on ASP.NET Core.
- **Language**: C# 13 with nullable reference types enabled and implicit usings.
- **Architecture**: Pragmatic Clean Architecture (Domain, Application, Infrastructure, Contracts, Api, Web, UnitTests, IntegrationTests).
- **Database Engine**: Microsoft SQL Server with Entity Framework Core 10 Code First (migrations, global query filters, rowversion concurrency tokens).
- **Web Frontend**: ASP.NET Core MVC (server-rendered shell & layouts) with TypeScript client modules compiled via Vite and responsive CSS design system.
- **Testing Harness**: xUnit, Microsoft.AspNetCore.Mvc.Testing, Entity Framework Core In-Memory/SQL Server test fixtures, and Puppeteer / Chromium / Edge automation scripts.

### 4. Current Stage & Roadmap
- **Phases 0–5**: **100% Complete & Manually Accepted**.
- **Phase 6**: *Review & Multi-Tier Approval Workflow, Observation Visibility Policies & Corrective Actions Tracker* — **Paused / Not Started**.
- **Phases 7–9**: *Reporting/Analytics, Notifications/Storage/Audit, Security/Deployment* — **Not Started**.

---

## Section B — Solution Architecture

### 1. Solution Projects (`EduScope.slnx`)
The solution adheres strictly to Clean Architecture dependency rules:

```
EduScope.Domain (Pure Domain Entities, Enums, Zero External Dependencies)
       ▲
       │
EduScope.Application (CQRS / Use Cases, Business Engines, Interfaces, FluentValidation)
       ▲                                                 ▲
       │                                                 │
EduScope.Infrastructure (EF Core DbContext, Identity, Persistence)    EduScope.Contracts (Shared DTOs, Requests)
       ▲                                                 ▲
       │                                                 │
EduScope.Api (REST Endpoints /api/v1/...)               │
       ▲                                                 │
       │                                                 │
EduScope.Web (ASP.NET Core MVC Frontend Shell + TypeScript)◄┘
```

#### Detailed Layer Responsibilities:
1. **`EduScope.Domain`**:
   - `Common/`: `BaseEntity`, `AuditableEntity`, `ITenantScopedEntity`, `IBranchScopedEntity`.
   - `Entities/Tenancy/`: `Tenant`, `School`, `Branch`.
   - `Entities/Packages/`: `Package`, `PackageVersion`, `PackageLimit`, `PackageFeature`.
   - `Entities/Subscriptions/`: `Subscription`, `SubscriptionUsage`.
   - `Entities/Academic/`: `AcademicSession`, `AcademicTerm`, `GradeClass`, `ClassSection`, `SubjectMaster`, `Student`, `StudentEnrollment`, `TeacherSubjectMapping`, `CoordinatorScopeGrant`.
   - `Entities/Templates/`: `AssessmentTemplate`, `TemplateVersion`, `TemplateCriterion`.
   - `Entities/Tasks/`: `AssignmentPlan`, `TaskOccurrence`.
   - `Entities/Assessments/`: `AssessmentInstance`, `AssessmentResponse`.
   - `Entities/Quality/`: `TeacherForm`, `TeacherFormResponse`, `CorrectiveAction`, `AssessmentObservationRelease`.
   - `Enums/DomainEnums.cs`: Authoritative domain enums (`TenantStatus`, `AssessmentStatus`, `TaskOccurrenceStatus`, `CriterionResponseType`, `CriterionScoringMode`, `SystemRole`, etc.).

2. **`EduScope.Application`**:
   - `Interfaces/`: `IAssessmentExecutionService`, `IAssignmentPlanService`, `ITaskRecurrenceService`, `IAssessmentReviewService`, `ITemplateService`, `IAcademicService`, `IStaffManagementService`, `IFeatureEntitlementService`, `ICurrentTenantContext`.
   - `Engines/`:
     - `AssessmentScoreCalculator`: Recursive mathematical calculation supporting Direct, Derived, Hybrid (preventing double-counting), and None/Group modes, normalized 0–100%, handling N/A exclusions.
     - `TaskRecurrenceService`: Recurrence calculator generating idempotency keys (`{planId}_{targetType}_{targetId}_{date:yyyyMMdd}`).
     - `TemplateHierarchyValidator`: Cycle detection and tree validation.

3. **`EduScope.Infrastructure`**:
   - `Persistence/EduScopeDbContext.cs`: EF Core DbContext with Global Query Filters on `TenantId` and branch scoping, entity mappings, composite indexes, cascading behaviors.
   - `Services/`: Implementations of application service interfaces (`AssessmentExecutionService`, `AssignmentPlanService`, `AssessmentReviewService`, `StaffManagementService`, `FeatureEntitlementService`).
   - `Identity/`: ASP.NET Core Identity integration with custom `ApplicationUser` (`AspNetUsers`).

4. **`EduScope.Contracts`**:
   - Shared DTOs and API contract requests/responses (`TaskContracts.cs`, `TemplateContracts.cs`, `AcademicContracts.cs`, `AuthContracts.cs`).
   - Ensures exact contract alignment across REST API, MVC Web, and automated integration tests.

5. **`EduScope.Api`**:
   - Versioned RESTful API (`/api/v1/...`).
   - Controllers: `AssessmentsController`, `TasksController`, `AssessmentAssignmentsController`, `AssessmentReviewsController`, `AssessmentTemplatesController`, `AcademicController`, `StaffController`, `AuthController`.
   - Global exception handling middleware returning RFC 7807 `ProblemDetails`.

6. **`EduScope.Web`**:
   - Server-rendered MVC application (`Controllers/`, `Views/`, `wwwroot/`).
   - Strongly-typed HTTP API Client: `IEduScopeApiClient` / `EduScopeApiClient`.
   - Client interactivity: Clean, vanilla TypeScript compiled via Vite, modal dialogs, dynamic rubric hierarchy tree, client-side search, responsive mobile/desktop design system.

7. **`tests/EduScope.UnitTests` & `tests/EduScope.IntegrationTests`**:
   - Unit tests covering scoring algorithms, working days, recurrence schedules, hierarchy cycle detection.
   - Integration tests covering end-to-end API workflows with authenticated personas (Principal Nadia, Coordinator Sana, Coordinator Usman, Teacher Ayesha) against real SQL Server test fixtures.

---

## Section C — Development Environment

### 1. Runtime & Tooling
- **Visual Studio**: Visual Studio 2026 / Visual Studio 2022 (v17.12+).
- **SDK**: .NET 10.0 SDK (`10.0.100` or newer).
- **Node.js**: v20+ (for Vite asset compilation and Puppeteer browser automation).
- **Database**: Microsoft SQL Server (LocalDB or Named Instance e.g. `Anjum-Mac`).

### 2. Multi-Project Launch URLs
- **Web API**: `https://localhost:7055` (Swagger OpenAPI at `https://localhost:7055/swagger`).
- **Web MVC Shell**: `https://localhost:7172`.
- Launch configuration is preconfigured via `EduScope.slnLaunch` for single-click (F5) multi-project startup.

### 3. Build & Test Commands

```powershell
# Clean solution
dotnet clean EduScope.slnx

# Debug Build
dotnet build EduScope.slnx --configuration Debug

# Release Build
dotnet build EduScope.slnx --configuration Release

# Run All Unit Tests
dotnet test tests/EduScope.UnitTests/EduScope.UnitTests.csproj --configuration Debug --no-build

# Run All Integration Tests
dotnet test tests/EduScope.IntegrationTests/EduScope.IntegrationTests.csproj --configuration Debug --no-build

# Run Complete Automated Test Suite (169 Tests)
dotnet test EduScope.slnx --configuration Debug --no-build
```

### 4. Configuration & Settings Files
- API Settings: `src/EduScope.Api/appsettings.json` and `appsettings.Development.json`.
- Web Settings: `src/EduScope.Web/appsettings.json` and `appsettings.Development.json`.
- Key connection strings:
  - `DefaultConnection`: Configured to SQL Server instance (e.g. `Server=Anjum-Mac;Database=EduScopeDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;`).

---

## Section D — Database Architecture

### 1. Core Data Model & Tenant Scoping
All entities inherit from `BaseEntity` (Guid `Id`, `CreatedAtUtc`) or `AuditableEntity` (`CreatedBy`, `LastModifiedAtUtc`, `LastModifiedBy`, `IsDeleted`, `DeletedAtUtc`, `DeletedBy`).
- `ITenantScopedEntity`: Implements `Guid TenantId { get; set; }` with EF Core Global Query Filter:
  `builder.Entity<T>().HasQueryFilter(e => e.TenantId == _currentTenantContext.TenantId);`
- `IBranchScopedEntity`: Implements `Guid TenantId`, `Guid SchoolId`, `Guid BranchId`.

### 2. Primary Database Entities & Schema Mappings

```
┌─────────────────┐       ┌─────────────────┐       ┌──────────────────┐
│   AssignmentPlan│ 1───* │  TaskOccurrence │ 1───* │AssessmentInstance│
└─────────────────┘       └─────────────────┘       └──────────────────┘
                                                             │ 1
                                                             │ *
                                                    ┌──────────────────┐
                                                    │AssessmentResponse│
                                                    └──────────────────┘
```

#### Detailed Definitions:
- **`AssignmentPlan`**:
  - The recurring definition for evaluations.
  - Attributes: `TemplateId`, `AssigneeUserId` (Coordinator), `TargetType` (`Teacher`, `Student`, `Class`), `GradeClassId`, `ClassSectionId`, `SubjectId`, `ExecutionMode` (`SingleTarget`, `PerStudent`), `Frequency` (`OneTime`, `Daily`, `Weekly`, `Monthly`, `Quarterly`), `StartDate`, `EndDate`, `DueDaysOffset`, `Status` (`Active`, `Paused`, `Completed`).
- **`TaskOccurrence`**:
  - The concrete scheduled event in the calendar.
  - Attributes: `AssignmentPlanId`, `ScheduledDate`, `DueDate`, `AssigneeUserId`, `TargetType`, `TargetId`, `Status` (`TaskOccurrenceStatus`), `IdempotencyKey` (`{planId}_{targetType}_{targetId}_{date:yyyyMMdd}`).
  - Occurrence Statuses: `Scheduled = 1`, `InProgress = 2`, `Submitted = 3`, `UnderReview = 4`, `Approved = 5`, `Returned = 6`, `Cancelled = 7`.
- **`AssessmentInstance`**:
  - The actual assessment evaluation sheet.
  - In `SingleTarget` mode: Exactly 1 instance exists per `TaskOccurrence`.
  - In `PerStudent` (Batch) mode: **N instances exist per `TaskOccurrence`** (one per active student in the roster).
  - Attributes: `TaskOccurrenceId`, `TemplateVersionId`, `TargetId` (StudentId or TeacherId), `TargetDisplayName`, `EvaluatorUserId`, `Status` (`AssessmentStatus`), `RawScoreEarned`, `MaxScorePossible`, `NormalizedPercentage`, `EvaluatorRemarks`, `ReturnReason`, `ReviewRemarks`, `SubmittedAtUtc`, `ApprovedAtUtc`, `RowVersion`.
  - Assessment Statuses: `Draft = 1`, `Submitted = 2`, `UnderReview = 3`, `Approved = 4`, `Returned = 5`.
- **`AssessmentResponse`**:
  - Individual rubric criterion answers.
  - Attributes: `AssessmentInstanceId`, `CriterionId`, `NumericScore`, `StringValue`, `IsNotApplicable`, `NotApplicableReason`, `Remarks`, `AttachmentFileId`.

---

## Section E — Database Environments and Safety

### 1. Two Physical Databases on `Anjum-Mac`

An empirical inspection of the SQL Server instance reveals two databases:

| Database Name | Intended Role | Current Record Count (Verified) | Current Status & Advice |
| :--- | :--- | :--- | :--- |
| **`EduScopeDb`** | **Active Development & Verification Database** | **175 Plans, 498 Occurrences, 1,772 Instances, 374 Responses, 155 TeacherForms** | Contains all manual testing history, user test occurrences (e.g. task `T-100247`), and verified states. **Must be preserved.** |
| **`EduScopeDb_New`** | **Fresh Testing Database Candidate** | **6 Plans, 1 Occurrence, 1 Instance, 0 Responses, 8 TeacherForms** (with complete master data: 66 Users, 280 Schools, 54 Classes, 56 Sections, 54 Subjects, 107 Students, 205 Enrollments, 395 Templates) | **Confirmed: Transactional cleanup has already been performed!** Master data is intact, but transactional records were cleaned. Reserved for fresh testing. |

### 2. Critical Database Safety Rules
1. **Never Reset or Truncate without Explicit User Instruction**: Never run `Drop-Database`, `EnsureDeleted`, or mass SQL deletion scripts against `EduScopeDb` or `EduScopeDb_New`.
2. **Never Run Ad-Hoc Unverified Migrations**: Always inspect existing schemas before generating migrations.
3. **Use Isolated In-Memory Fixtures for Automated Testing**: Automated integration tests in `EduScope.IntegrationTests` create isolated ephemeral databases per test suite run.

---

## Section F — Phase-by-Phase Implementation History

### Phase 1 — Solution Foundation & MVC Shell
- **Objectives**: Establish Clean Architecture solution structure on .NET 10 LTS, EF Core DbContext, Swagger OpenAPI, and MVC Razor frontend with EduScope UI CSS design system.
- **Completed Work**: Projects created; ITenantScoped global query filters implemented; ASP.NET Core Identity wired; standard ProblemDetails error envelopes added.
- **Verification**: 14 automated tests passing.

### Phase 1B — MVC Frontend Routing & Interaction Foundation
- **Objectives**: Build semantic MVC controllers for all 19 functional modules with active route highlighting, criteria rubric view, 404/403 handlers, and typed Web API client.
- **Completed Work**: Dedicated controllers, typed client, and rubric hierarchy viewer implemented.
- **Verification**: 43 automated tests passing.

### Phase 2 — Multi-Tenant SaaS, Packages, Subscriptions & Security
- **Objectives**: Implement multi-tenant organizational hierarchy, package catalog with versioned limits, subscription state machine (Trial → Active → Grace → Suspended), and platform admin console.
- **Completed Work**: `Tenant`, `School`, `Branch`, `Package`, `Subscription` entities; concurrency-safe `FeatureEntitlementService`.
- **Hotfix Applied**: Reconciled cookie authentication with Identity; fixed `/auth/login` redirect paths; implemented deterministic role landing service.
- **Verification**: 77 automated tests passing.

### Phase 3 — Academic Master Data & Scope Management
- **Objectives**: Manage academic sessions, grade classes, sections, subjects, students, enrollments, and coordinator scope resolution.
- **Completed Work**: Full academic entities; multi-branch scope grants; `ICoordinatorScopeService` with additive wildcard rules.
- **Hotfixes Applied**: Resolved session `IsCurrent` model binding collision (BUG-301); resolved unenrolled student transfer guards (BUG-302).
- **Verification**: 101 automated tests passing (17 Unit + 84 Integration).

### Phase 4 — Dynamic Assessment Templates, Scoring Engine & Teacher Forms
- **Objectives**: Infinite-depth criteria builder with cycle detection; scoring calculation engine (Direct, Derived, Hybrid, None/Group); teacher progress declaration forms.
- **Completed Work**: Published version immutability; live calculation preview endpoint; teacher form assignment and submission.
- **Hotfixes Applied**: Template sibling reordering fix (BUG-401–BUG-409); preview calculation debounce and Radio button value serialization fix (BUG-410); template archiving without soft-delete corruption (BUG-411).
- **Verification**: 132 automated tests passing (30 Unit + 102 Integration).

### Phase 5 — Coordinator Task Assignments, Scheduling & Academic Assessment Execution
- **Objectives**: Recurring assignment planner (`AssignmentPlan`), recurrence engine (`TaskRecurrenceService`), academic calendar (`/calendar`), My Tasks workspace (`/tasks`), assessment execution form (`/tasks/{id}`), and supervisor review queue (`/reviews`).
- **Completed Work**: 
  - Dynamic rubric form execution supporting Rating 1–5, Yes/No, Numeric Marks, Percentage, Remarks, and N/A exclusions.
  - Draft autosaving preserving exact numeric 0.
  - Strict separation of evaluator and supervisor roles.
  - Student batch assessment execution with roster expansion.
  - Independent student submission, review, approval, and return.
- **Hotfixes Applied**:
  - `TSK-504`: Resolved 117 CS0111 duplicate-member compilation errors in API client.
  - `TSK-505`: Fixed numeric zero draft persistence and test fixture isolation.
  - `TSK-506`: Added UI buttons for occurrence generation and fixed CriterionId foreign key lookups.
  - `TSK-507`: Form hierarchy rendering, structural heading exclusion, type-specific inputs, numeric range enforcement `[MinScore, MaxScore]`, and Save Draft concurrency fix.
  - `TSK-508`: Principal vs. Coordinator authorization defense-in-depth, preventing cross-role edits.
  - `TSK-509`: Student batch roster expansion for grade-scoped plans, coordinator reassignment modal binding, and recurrence feedback clarification.
  - `TSK-510`: Supervisor Approve/Return action bar on `/tasks/{id}`, instant search and target filters on `/reviews`, decoupled student review statuses, and dynamic input locking.
  - `TSK-511`: Preserved ratings display in read-only supervisory inspection, coordinator re-editing on repeated return, dummy roster instance exclusion, and in-memory draft sync.
- **Final Verification**: 169 automated tests passing (44 Unit + 125 Integration, 100% Green); Debug & Release builds clean (0 errors, 0 warnings); user manual acceptance confirmed.

---

## Section G — Detailed Phase 5 Functional Architecture

### 1. End-to-End Assignment & Execution Flow

```
1. Principal Creates Plan ────────► 2. Recurrence Engine ────────► 3. Coordinator Opens Task
   (/assignments)                     Generates Occurrence            (/tasks/{id})
   - Template TMP-102                 - Checks Working Days           - Expands Active Students
   - Assignee: Sana Fatima            - Idempotency Hash              - Isolated Tab Responses
   - Grade 8 (PerStudent)             - TaskOccurrence Created        - Validates Inputs
         │                                                                   │
         ▼                                                                   ▼
6. Parent Task Finalized ◄──────── 5. Principal Reviews ◄───────── 4. Coordinator Submits
   - If all Approved -> Approved      (/reviews or /tasks/{id})       - Status -> Submitted
   - If any Returned -> Returned      - Approve Student 1 (Approved)  - Sibling Drafts Intact
   - If any Draft -> InProgress       - Return Student 2 (Returned)   - Read-Only Supervisor View
```

### 2. Technical Component Mappings

| Functional Area | API Route | Application Interface & Service | MVC Web Controller & View | Client-Side Interaction / JS |
| :--- | :--- | :--- | :--- | :--- |
| **Assignment Plans** | `POST /api/v1/assessment-assignments` | `IAssignmentPlanService` (`AssignmentPlanService.cs`) | `AssignmentsController.cs` (`Views/Assignments/Index.cshtml`) | Modal form binding, validation, status toggle. |
| **Occurrence Generation** | `POST /api/v1/assessment-assignments/{id}/generate` | `ITaskRecurrenceService` (`TaskRecurrenceService.cs`) | `AssignmentsController.cs` & `CalendarController.cs` | Toolbar & row-level generate buttons with clear status banners. |
| **Task Details & Roster** | `GET /api/v1/tasks/{id}/details?instanceId={guid}` | `IAssessmentExecutionService` (`AssessmentExecutionService.cs`) | `TasksController.cs` (`Views/Tasks/Details.cshtml`) | Auto-roster expansion, active student switching, in-memory caching. |
| **Save Draft** | `POST /api/v1/assessments/{instanceId}/draft` | `IAssessmentExecutionService` (`AssessmentExecutionService.cs`) | `TasksController.cs` (`SaveDraft` action) | Partial input persistence strictly preserving 0.0m values. |
| **Submit Assessment** | `POST /api/v1/assessments/{instanceId}/submit` | `IAssessmentExecutionService` (`AssessmentExecutionService.cs`) | `TasksController.cs` (`SubmitAssessment` action) | Strict client & server validation of mandatory criteria and score bounds. |
| **Review Queue** | `GET /api/v1/assessment-reviews/pending` | `IAssessmentReviewService` (`AssessmentReviewService.cs`) | `ReviewsController.cs` (`Views/Reviews/Index.cshtml`) | Real-time search filter, category pills (All, Students, Teachers), inspect link. |
| **Approve / Return** | `POST /api/v1/assessment-reviews/{id}/approve` & `/return` | `IAssessmentReviewService` (`AssessmentReviewService.cs`) | `TasksController.cs` (`ApproveAssessment`, `ReturnAssessment`) | Header action bar & top banner on `/tasks/{id}`, return reason validation. |

---

## Section H — Phase 5 Test 11: Complete History

### 1. Test Scenario Context
- **Target Task**: `T-100247` (`TaskOccurrenceId: 02a296c4-46e9-4741-a807-6cc34859c814`).
- **Plan Title**: `Class8 Student Notebook Inspection`.
- **Template**: `Student Notebook Inspection (TMP-102 v1)`.
- **Execution Mode**: `PerStudent` (Batch).
- **Assigned Evaluator**: `Sana Fatima` (`sana@greenfield.edu.pk`).
- **Supervisor**: `Nadia Siddiqui` (`nadia@greenfield.edu.pk`).
- **Enrolled Students**: `Adan Saeed` (Roll: 12345) and `Hamza Ali` (Roll: 07-023).

### 2. Comprehensive Resolution Log across Test 11

| # | Issue Identified | Root Cause | Exact Resolution | Automated Test |
| :--- | :--- | :--- | :--- | :--- |
| **1** | Generic form shown instead of student roster | Plan target was `Grade 8` with null section; recurrence engine defaulted to dummy placeholder `Grade 8- Roster`. | Expanded active enrolled students across all sections of the grade and auto-cleaned placeholder instances. | `Scenario21` |
| **2** | Cross-student draft response leakage | JavaScript `switchStudent` did not maintain isolated client state. | Added in-memory response map per student ID, updating active values before tab switching. | `Scenario21` |
| **3** | Coordinator reassignment failed with `Guid.Empty` | Modal used `NewCoordinatorUserId` while contract had `NewAssigneeUserId`. | Added alias properties in `ReassignCoordinatorRequest` with dual getters/setters. | `Scenario21` |
| **4** | Missing Approve/Return buttons on `/tasks/{id}` | `Details.cshtml` only evaluated evaluator permissions; supervisors had no action buttons on the execution page. | Added `#supervisor-actions-bar` and `#callout-supervisor-review` with Approve and Return modal triggers. | `Scenario22` |
| **5** | Missing parent task title in `/reviews` | Review table rendered template code rather than user plan/task title. | Prominently rendered `TaskTitle` in bold, section badges, and instant search toolbar. | `Scenario22` |
| **6** | Saved ratings not displayed in supervisory view (Defect 1) | `GetTaskDetailsAsync` ignored `instanceId` and defaulted to Adan Saeed (Approved); criteria codes were not eager-loaded; `isInitialLoad` wiped in-memory cache. | Parameterized `instanceId`, eager-loaded `TemplateVersion.Criteria`, guarded initial load, and added high-contrast blue/white styling for read-only `.sel` buttons. | `Scenario19` |
| **7** | Coordinator locked out on second return (Defect 2) | Orphan dummy placeholder held `Draft` status and was chosen as primary; editability checked supervisor role before evaluator role. | Filtered out dummy instances, evaluated editability strictly per student `isEvaluator && (isDraft || isReturned)`, and synced draft responses on save. | `Scenario19` |

### 3. Final Verification Baseline
- **Build Status**: Clean Debug & Release builds (0 errors, 0 warnings).
- **Unit Tests**: 44 Passed.
- **Integration Tests**: 125 Passed (including `Scenario19`, `Scenario21`, `Scenario22`).
- **Total Passing Tests**: **169 Passed, 0 Failed, 0 Skipped (100% Green)**.
- **User Acceptance**: **The user has confirmed that task T-100247 is now working correctly.**

---

## Section I — Current Testing Status

### 1. Acceptance Matrix

| Phase / Test Module | Automated Unit Tests | Automated Integration Tests | Headless Browser Automation | User Manual Verification | Final Acceptance Status |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Phase 1 & 1B** | 9 Passed | 34 Passed | Verified | Confirmed | **Accepted** |
| **Phase 2 & Hotfixes** | 12 Passed | 65 Passed | Verified | Confirmed | **Accepted** |
| **Phase 3 & Hotfixes** | 17 Passed | 84 Passed | Verified | Confirmed | **Accepted** |
| **Phase 4 & Hotfixes** | 30 Passed | 102 Passed | Verified | Confirmed | **Accepted** |
| **Phase 5 (Tests 1–10)** | 44 Passed | 122 Passed | Verified | Confirmed | **Accepted** |
| **Phase 5 (Test 11)** | 44 Passed | 125 Passed | Verified | **Confirmed Working** | **Accepted** |
| **Phase 6** | Not Started | Not Started | Not Started | Not Started | **PAUSED** |

---

## Section J — Known Issues and Technical Debt

The following observations are cataloged for future consideration (do NOT reopen Phase 5 for these):
1. **Target Display-Name Matching for Dummy Placeholders**:
   - `AssessmentExecutionService.cs` cleans up legacy placeholder instances matching `TargetDisplayName.EndsWith("- Roster")` with 0 responses. Future phases could consider adding an explicit boolean column `IsPlaceholder` to `AssessmentInstances` if batch initialization logic is revised.
2. **Parent Task Return Reason Display**:
   - In student batch occurrences, if one student is returned, the parent task occurrence status reflects `Returned`. In `Tasks/Index.cshtml`, the task card displays the occurrence-level return reason. Individual student return reasons are stored at the `AssessmentInstance` level.
3. **Database Index Optimization for Reviews Queue**:
   - As transaction volume grows, adding a composite index on `AssessmentInstances(TenantId, Status, EvaluatorUserId)` will optimize `/api/v1/assessment-reviews/pending` queries.

---

## Section K — Project Development Rules

Any engineer or AI agent working on EduScope must strictly adhere to these directives:
1. **Read Before Touch**: Review `AGENTS.md`, `TASKS.md`, `PROGRESS.md`, and this Master Handoff before editing code.
2. **Write Once, Reuse Anywhere**: Check existing services, contracts, and helpers before creating new classes.
3. **No Mocks in Production Routes**: All features must persist to SQL Server through EF Core.
4. **Tenant & Branch Isolation is Absolute**: Global query filters must be respected on every read and write.
5. **API-First Architecture**: All domain logic lives in `EduScope.Application` and is exposed via versioned endpoints in `EduScope.Api`. MVC controllers consume the API client.
6. **Task & Progress Synchronization**: Update `TASKS.md`, `PROGRESS.md`, and `CHANGELOG.md` upon completing tasks.
7. **Compilation & Test Verification**: Verify 0 warnings/errors in Debug and Release, and confirm 100% test pass rates before reporting completion.
8. **Never Modify Databases Without Permission**: Never delete or truncate `EduScopeDb` or `EduScopeDb_New`.
9. **Phase 6 Requires Explicit Authorization**: Do not begin Phase 6 implementation without direct user instructions.

---

## Section L — Next Development Phase (Phase 6 Preview)

### 1. Phase 6 Objectives: Review & Multi-Tier Approval Workflow
According to `docs/` specifications and `TASKS.md`:
- **`TSK-601`**: Multi-Tier Approval Workflow (HOD -> Senior Coordinator -> Principal review policies; mandatory approval comments; escalation paths).
- **`TSK-602`**: Observation Visibility & Teacher Response (Policy-driven release of coordinator evaluations to teachers; teacher acknowledgement and rebuttal workflow).
- **`TSK-603`**: Corrective Actions Tracker (`CorrectiveAction` items with severity, deadlines, action plans, evidence attachments, and closure verification).

### 2. Implementation Readiness
- Database entities (`CorrectiveAction`, `AssessmentObservationRelease`) already exist in `EduScope.Domain.Entities.Quality`.
- Contract models exist in `EduScope.Contracts`.
- **Status: PAUSED pending explicit user authorization in the new conversation.**

---

## Section M — New Conversation Startup Instructions

When opening a new Antigravity conversation, provide the following prompt to ensure immediate, zero-friction continuity:

```markdown
Hello Antigravity. We are continuing the development of EduScope (.NET 10 LTS Clean Architecture SaaS School Assessment Portal).

Phase 5 has been officially completed, verified, and accepted by the user (169 passing automated tests, Debug/Release builds clean, task T-100247 fully verified).

Please perform the following startup protocol:
1. Read the comprehensive master handoff file: `docs/EDUSCOPE_MASTER_PROJECT_HANDOFF_PHASE_1_TO_5.md`.
2. Inspect `AGENTS.md`, `TASKS.md`, and `PROGRESS.md` to understand repository rules and current phase status.
3. Acknowledge that:
   - Phases 1 through 5 are accepted and closed.
   - Phase 6 is currently PAUSED and not yet authorized for implementation.
   - Database safety is paramount: never truncate, reseed, or modify `EduScopeDb` or `EduScopeDb_New`.
4. Confirm your readiness and summarize the key architectural rules. DO NOT implement any code changes until I provide the specific instructions for the next task.
```
