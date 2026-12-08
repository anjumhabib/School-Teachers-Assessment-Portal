# EduScope — Role & Permission Matrix

## 1. System Role Catalog

| Role Code | Role Display Name | Primary Scope | Typical User |
| :--- | :--- | :--- | :--- |
| `PlatformAdmin` | Platform AppAdmin | System-wide (All tenants) | SaaS Operator / System Engineer |
| `Owner` | Organization Owner / Director | Organization-wide (All Schools/Branches) | School System Owner / Trustee |
| `Principal` | School Principal | School-wide (All Campuses in School) | Institutional Principal |
| `AcademicHead` | Academic Head / Vice Principal | School / Campus Academic Scope | Academic Director |
| `BranchManager` | Branch Manager / Campus Principal | Assigned Campus/Branch | Campus In-Charge |
| `SeniorCoordinator` | Senior Academic Coordinator | Assigned Grades / Campuses | Senior Instructional Coach |
| `Coordinator` | Academic Coordinator | Assigned Grades / Sections / Subjects | Subject / Grade Coordinator |
| `HOD` | Head of Department | Assigned Subject across Grades | Department Chair |
| `Teacher` | Teacher | Assigned Classes & Sections | Subject Teacher / Class Teacher |
| `SchoolAdmin` | School Administrator | Campus Master Data & Operations | Registrar / Data Entry Admin |
| `ManagementViewer` | Management Viewer | Organization or School | Board Member / Auditor |

---

## 2. Granular Permissions Catalog

- **Platform**: `Platform.Packages.Manage`, `Platform.Tenants.Manage`, `Platform.Audit.View`, `Platform.Support.Access`
- **Tenancy & School**: `Tenant.Profile.View`, `Tenant.Profile.Edit`, `School.Manage`, `Branch.Manage`, `Subscription.Manage`
- **Academic Setup**: `Academic.Sessions.Manage`, `Academic.Structure.Manage`, `Academic.Mappings.Manage`
- **Staff & Access**: `Users.Manage`, `Roles.Assign`, `Scopes.Assign`
- **Students**: `Students.View`, `Students.Manage`, `Students.Enroll`
- **Templates**: `Templates.View`, `Templates.Create`, `Templates.Edit`, `Templates.Publish`, `Templates.Archive`
- **Assignments & Tasks**: `Assignments.Create`, `Assignments.Manage`, `Tasks.ViewAssigned`, `Tasks.Execute`, `Tasks.Submit`
- **Reviews & Approvals**: `Reviews.View`, `Reviews.Approve`, `Reviews.Return`
- **Teacher Forms**: `TeacherForms.Submit`, `TeacherForms.ViewAll`, `TeacherForms.Review`
- **Observations & Feedback**: `Observations.ViewOwn`, `Observations.Release`, `Observations.Acknowledge`
- **Corrective Actions**: `Actions.Create`, `Actions.UpdateOwn`, `Actions.Close`, `Actions.ViewAll`
- **Reports & Analytics**: `Reports.ViewScoped`, `Reports.ViewConsolidated`, `Reports.ExportDOCX`, `Reports.ExportPDF`, `Reports.ExportCSV`
- **Settings & Audit**: `Settings.View`, `Settings.Edit`, `Audit.View`

---

## 3. Role-to-Permission Matrix

| Permission | PlatformAdmin | Owner | Principal | SeniorCoord | Coordinator | HOD | Teacher | SchoolAdmin | Viewer |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `Platform.*` | **YES** | NO | NO | NO | NO | NO | NO | NO | NO |
| `Tenant.Profile.*` | YES (support) | **YES** | Read | Read | NO | NO | NO | NO | Read |
| `School.Manage` | YES | **YES** | Read | NO | NO | NO | NO | NO | Read |
| `Branch.Manage` | YES | **YES** | Read | NO | NO | NO | NO | NO | Read |
| `Subscription.Manage` | **YES** | **YES** | NO | NO | NO | NO | NO | NO | NO |
| `Academic.*` | NO | Read | **YES** | Read | NO | Read | NO | **YES** | Read |
| `Users.Manage` | NO | **YES** | **YES** | NO | NO | NO | NO | **YES** | NO |
| `Students.*` | NO | Read | **YES** | Read | Read(Scoped)| Read(Scoped)| Read(Class)| **YES** | Read |
| `Templates.Create/Edit` | NO | Read | **YES** | **YES** | NO | Read | NO | Read | Read |
| `Templates.Publish` | NO | NO | **YES** | **YES** | NO | NO | NO | NO | NO |
| `Assignments.Manage` | NO | Read | **YES** | **YES** | NO | Read | NO | **YES** | Read |
| `Tasks.Execute` | NO | NO | YES | YES | **YES** | YES | NO | NO | NO |
| `Reviews.Approve` | NO | Read | **YES** | **YES** | NO | **YES** | NO | NO | Read |
| `TeacherForms.Submit` | NO | NO | NO | NO | NO | NO | **YES** | NO | NO |
| `TeacherForms.Review` | NO | Read | **YES** | **YES** | **YES** | **YES** | NO | NO | Read |
| `Observations.ViewOwn`| NO | Read | YES | YES | YES | YES | **YES** | NO | Read |
| `Observations.Release`| NO | NO | **YES** | **YES** | NO | **YES** | NO | NO | NO |
| `Actions.Close` | NO | Read | **YES** | **YES** | **YES** | **YES** | NO | NO | Read |
| `Reports.Consolidated`| NO | **YES** | **YES** | Scoped | NO | NO | NO | NO | **YES** |
| `Reports.Export` | NO | **YES** | **YES** | **YES** | **YES** | **YES** | NO | Read | **YES** |
| `Settings.Edit` | NO | **YES** | **YES** | NO | NO | NO | NO | Read | NO |
| `Audit.View` | **YES** | **YES** | **YES** | Read | NO | NO | NO | Read | Read |

---

## 4. Scoping Enforcement Rules

1. **Hierarchy Check**: Even if a user has `Tasks.Execute`, they can ONLY execute tasks where `AssigneeUserId == CurrentUserId` or they hold a supervisory role in the task's assigned `BranchId`.
2. **Subject Scoping**: An HOD with `Reviews.Approve` can ONLY approve reviews for their assigned Subject.
3. **Teacher Isolation**: A Teacher can NEVER see another teacher's observations or submitted forms unless explicitly granted an academic supervisor role.
4. **Deny By Default**: If a permission or branch grant is not explicitly found, authorization fails with `403 Forbidden`.

---

## 5. Role-Based Default Landing Pages & Navigation

### Landing Page Resolution (`ILandingPageService`)

| Role | Landing Page Route | Authorized Modules |
| :--- | :--- | :--- |
| `PlatformAdmin` | `/platform` | Global Overview, Organizations, SaaS Packages, Subscriptions, Audit Trail, Settings |
| `Owner` | `/organization/dashboard` | Organization Dashboard, Schools & Campuses, Subscriptions, Reports, Analytics, Settings, Audit |
| `Principal` | `/dashboard` | Academic Overview, Tasks, Planner, Assessments, Academic Setup, Students, Staff, Builder, Assignments, Reviews, Corrective Actions, Reports, Analytics, Settings, Audit |
| `VicePrincipal` / `AcademicHead` | `/dashboard` | Academic Overview, Tasks, Planner, Assessments, Academic Setup, Students, Staff, Builder, Assignments, Reviews, Actions, Reports, Analytics |
| `SeniorCoordinator` | `/dashboard` | Academic Overview, My Tasks, Planner, Assessments, Assignments, Reviews, Corrective Actions, Reports, Analytics, Notifications |
| `Coordinator` | `/tasks` | My Tasks, Planner, Assessments, Corrective Actions, Reports, Notifications |
| `Teacher` | `/teacher-forms` | My Assigned Forms, My Observations, Corrective Actions, Notifications |
| `HOD` | `/dashboard` | Academic Overview, Tasks, Planner, Assessments, Teacher Forms, Reviews, Actions, Reports, Analytics |
| `SchoolAdmin` | `/academic` | Academic Setup, Students & Enrollments, People & Access, Overview, Settings, Audit Trail |
| `ManagementViewer` | `/analytics` | Performance Analytics, Consolidated Reports, Overview |

### Deterministic Multi-Role Precedence

When a user has multiple assigned roles, the landing page is resolved using the following strict priority:
`PlatformAdmin` > `Owner` > `Principal` > `VicePrincipal` > `AcademicHead` > `SeniorCoordinator` > `Coordinator` > `HOD` > `SchoolAdmin` > `Teacher` > `ManagementViewer`.

### Phase 6.1 Approval & Review Oversight Policy

- **Academic Reviewers (Approve / Return Eligible)**:
  - **Single-Tier**: `Principal`, `VicePrincipal`, `AcademicHead`, `SeniorCoordinator`, `HOD`, `HeadOfDepartment`.
  - **Two-Tier Tier 1**: `SeniorCoordinator`, `HOD`, `HeadOfDepartment` (advances `Submitted` → `UnderReview` Tier 2; cannot finalize).
  - **Two-Tier Tier 2**: `Principal`, `VicePrincipal`, `AcademicHead` (finalizes `UnderReview` Tier 2 → `Approved`; cannot approve at Tier 1).
  - Sidebar/mobile label: **Pending Reviews** (`/reviews`).
- **Read-Only Oversight Roles**:
  - `PlatformAdmin` (requires explicit tenant/branch support context on `/reviews`), `Owner`, and `SchoolAdmin` have **read-only oversight** (`CanApprove = false`, `CanReturn = false`, `403 Forbidden` on `POST /api/v1/assessment-reviews/{id}/approve` and `/return` unless the user also holds an explicit academic reviewer role).
  - Sidebar/mobile label: **Review Oversight** (`/reviews`).

### Phase 6.2 Observation Release, Visibility & Acknowledgement Policy

- **Teacher (`/observations`, `/observations/{id}`)**:
  - Views **only** own `Approved`, `IsReleased = true`, `TargetType = Teacher` observations. Student batch assessments and unreleased `ManualRelease` observations are excluded (`404 Not Found` on direct GUID access).
  - Can acknowledge own released observations (`POST /api/v1/observations/{id}/acknowledge`) with optional `TeacherReflectionNotes` (max 2000 chars); acknowledgement is idempotent and immutable.
  - Cannot view another teacher's observations, cannot release observations (`403 Forbidden`), and cannot modify scores, responses, or approval history.
- **Academic Supervisors (`Principal`, `VicePrincipal`, `AcademicHead`, `SeniorCoordinator`, `HOD`, `HeadOfDepartment`)**:
  - View scoped approved teacher observations (both awaiting release and released/acknowledged).
  - May release approved teacher observations under `ManualRelease` within their authorized school/branch scope (`POST /api/v1/observations/{id}/release`).
- **Administrative Oversight (`Owner`, `SchoolAdmin`, `PlatformAdmin` with explicit tenant/branch context) & `Coordinator`**:
  - `Owner`, `SchoolAdmin`, and `PlatformAdmin` (in support context) have **read-only** observation oversight (`CanRelease = false`, `403 Forbidden` on `POST /release`).
  - `Coordinator` has no automatic observation release authority (`403 Forbidden` on `/awaiting-release` and `/release`).

### Phase 6.3 Corrective Actions Tracker Policy (`/corrective-actions`, `/api/v1/corrective-actions/*`)

- **Teacher**:
  - Views **only** own assigned actions (`AssignedToUserId == CurrentUserId`). Actions linked to an unreleased `Teacher` observation (`IsReleased == false`) are hidden from lists, counts, and detail/evidence endpoints (`404 Not Found`) until the parent observation is released.
  - Can `Start Work`, `Add Progress Update`, attach evidence, and `Submit for Verification` on own visible actions **only in editable states (`Open`, `InProgress`, `ReturnedForWork`)**; submitted work is locked (`409 Conflict`) while `UnderReview` (`Awaiting Verification`).
  - Cannot create, assign/reassign, verify/close, return, reopen, cancel, or forge `SupervisorComment` entries (`403 Forbidden`).
- **Coordinator**:
  - Views and works on own assigned actions (`Start`, `Add Update`, `Submit` in editable states only; locked in `UnderReview`).
  - Cannot self-verify or create/close other staff actions unless holding an explicit academic supervisory role (`403 Forbidden`).
- **Academic Supervisors (`Principal`, `AcademicHead` school-scoped; `SeniorCoordinator`, `HOD` branch-scoped)**:
  - May create actions (from approved assessments or branch-scoped), assign/reassign to active in-scope staff, edit non-closed details, post `Supervisor Comment` / `Review Comment` (non-assignee only, without evidence replacement or status change), `Verify & Close` (prohibited on self-assigned or self-submitted actions, including after reassignment), `Return for More Work` (mandatory reason), `Reopen` (mandatory reason), and `Cancel` (mandatory reason).
  - When an academic supervisor is the current assignee, assignee restrictions take precedence: they can `Start`, `Add Progress Update` (while editable), and `Submit`, but cannot `Edit`, `Reassign`, `Cancel`, `Reopen`, `Verify`, or `Return` their own action (`403 Forbidden`).
- **Administrative Oversight (`Owner`, `SchoolAdmin`, `PlatformAdmin` in tenant/support context)**:
  - **Read-only** oversight (`CanCreate = false`, `CanVerifyAndClose = false`, `403 Forbidden` on creation/verification/return/reopen/cancel).
