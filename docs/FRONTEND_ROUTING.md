# EduScope — Frontend Routing, Navigation & Interaction Architecture (Phase 1B)

## 1. Overview & Architectural Policy

EduScope implements an **API-First, Multi-Route ASP.NET Core MVC Razor + Modern TypeScript** architecture.
- **Server Routing**: Every major module possesses a dedicated controller, view, and canonical URL (`/dashboard`, `/tasks`, `/assessments`, etc.).
- **Direct Entry, Bookmarks & History**: All routes support direct browser navigation, bookmarks, browser Back/Forward history, and page refreshes without state loss.
- **Clean Architecture & Separation of Concerns**: MVC controllers contain zero direct database access or duplicate domain logic. All data retrieval executes via `IEduScopeApiClient` communicating over HTTPS with `EduScope.Api` (`/api/v1/...`).
- **Semantic HTML & Navigation**: Navigation menus use accessible `<a>` anchor tags with active route highlighting driven by `ViewBag.ActiveModule`.
- **Honest UI State**: Controls scheduled for future phases (such as Phase 4 workflow wizards, Phase 5 scoring engines, Phase 6 approvals, and Phase 7 exports) are labeled with badges and informative modals rather than deceptive dummy toast alerts.

---

## 2. Complete Module Route Catalog

| URL Route | Controller | View Path | Active Module Key | Description |
|---|---|---|---|---|
| `/` | `HomeController` | Redirects to `/dashboard` | `overview` | Default entry point redirecting to dashboard |
| `/auth/login` | `AuthController` | `Views/Auth/Login.cshtml` | `auth` | Authentication entry point with ReturnUrl support |
| `/auth/logout` | `AuthController` | Redirects to `/auth/login` | `auth` | Invalids cookie session and clears client credentials |
| `/auth/access-denied` | `AuthController` | `Views/Auth/AccessDenied.cshtml` | `auth` | HTTP 403 Access Denied error view |
| `/platform` | `PlatformController` | `Views/Platform/Index.cshtml` | `platform` | Platform Admin global operations dashboard |
| `/organization/dashboard` | `PlatformController` | `Views/Platform/OrganizationDashboard.cshtml` | `org-dashboard` | Organization Owner director overview & campus hierarchy |
| `/platform/packages` | `PlatformController` | `Views/Platform/Packages.cshtml` | `packages` | SaaS packages, feature tiers, limits, and pricing catalog |
| `/platform/subscriptions` | `PlatformController` | `Views/Platform/Subscriptions.cshtml` | `subscriptions` | Multi-tenant subscriptions ledger & provisioning |
| `/platform/organizations` (or `/tenants`) | `PlatformController` | `Views/Platform/Organizations.cshtml` | `tenants` | Multi-school tenant administration & campuses |
| `/dashboard` | `DashboardController` | `Views/Dashboard/Index.cshtml` | `overview` | Academic snapshot, KPI metrics, recent activity |
| `/tasks` | `TasksController` | `Views/Tasks/Index.cshtml` | `tasks` | Assigned assessment tasks list from SQL Server via Web API |
| `/tasks/{id}` | `TasksController` | `Views/Tasks/Details.cshtml` | `tasks` | Comprehensive task details, context card, criteria rubric tree |
| `/calendar` | `CalendarController` | `Views/Calendar/Index.cshtml` | `calendar` | Weekly academic assessment planner |
| `/assessments` | `AssessmentsController` | `Views/Assessments/Index.cshtml` | `assessments` | Coordinator assessment records and evaluations |
| `/teacher-forms` | `TeacherFormsController` | `Views/TeacherForms/Index.cshtml` | `teacherForms` | Teacher self-declaration syllabus progress forms |
| `/observations` | `ObservationsController` | `Views/Observations/Index.cshtml` | `observations` | Released coordinator feedback & teacher commendations |
| `/academic` | `AcademicController` | `Views/Academic/Index.cshtml` | `academic` | Sessions, grades, classes, sections, subject offerings |
| `/students` | `StudentsController` | `Views/Students/Index.cshtml` | `students` | Student registry and class enrollment rosters |
| `/staff` (or `/directory`) | `StaffController` | `Views/Staff/Index.cshtml` | `directory` | Staff directory, coordinator scopes & access control |
| `/templates` | `TemplatesController` | `Views/Templates/Index.cshtml` | `templates` | Versioned assessment templates & rubric builder |
| `/templates/{id}/builder` | `TemplatesController` | `Views/Templates/Builder.cshtml` | `templates` | Criteria tree builder, reordering, modals, publishing |
| `/templates/{id}/preview` | `TemplatesController` | `Views/Templates/Preview.cshtml` | `templates` | Live preview score calculation with interactive inputs |
| `POST /templates/{id}/archive` | `TemplatesController` | Redirect to `/templates` | `templates` | Soft-archives template and marks draft versions archived |
| `POST /templates/{id}/update` | `TemplatesController` | Redirect to `/templates` | `templates` | Updates template metadata and active status |
| `POST /templates/preview-calculate` | `TemplatesController` | JSON Result | `templates` | Proxies live scoring payloads to API calculation engine |
| `/assignments` | `AssignmentsController` | `Views/Assignments/Index.cshtml` | `assignments` | Recurring scheduling & coordinator assignment rules |
| `/reviews` | `ReviewsController` | `Views/Reviews/Index.cshtml` | `reviews` | Supervisory quality assurance & approval queue |
| `/corrective-actions` (or `/actions`) | `CorrectiveActionsController` | `Views/CorrectiveActions/Index.cshtml` | `actions` | Remedial plans, action owners & resolution tracking |
| `/reports` | `ReportsController` | `Views/Reports/Index.cshtml` | `reports` | Official DOCX/PDF reports & data export archives |
| `/analytics` (or `/insights`) | `AnalyticsController` | `Views/Analytics/Index.cshtml` | `insights` | Departmental performance trends & score distributions |
| `/notifications` | `NotificationsController` | `Views/Notifications/Index.cshtml` | `notifications` | System alerts, deadline reminders & audit triggers |
| `/settings` | `SettingsController` | `Views/Settings/Index.cshtml` | `settings` | Institutional policies, approval thresholds & rules |
| `/audit` | `AuditController` | `Views/Audit/Index.cshtml` | `audit` | Immutable compliance audit trail |
| `/tenants` (or `/platform/tenants`) | `PlatformController` | `Views/Platform/Tenants.cshtml` | `tenants` | Multi-school tenant administration & packages |

---

## 3. Web-to-API Client Architecture

### Contracts
- `EduScope.Contracts.Tasks.TaskDto`: Strongly-typed task contract carrying task code, template details, assignee, target context, schedule dates, status, score, remarks, school, branch, and rubric criteria.
- `EduScope.Contracts.Tasks.TaskCriterionDto`: Criterion contract defining code, title, parent relationship, response type, scoring mode, max score, weight, isRequired, and existing response.

### Client Service
- Interface: `src/EduScope.Web/Services/IEduScopeApiClient.cs`
- Implementation: `src/EduScope.Web/Services/EduScopeApiClient.cs`
- Registered in `Program.cs` via `AddHttpClient<IEduScopeApiClient, EduScopeApiClient>` with base address pointing to `ApiSettings:BaseUrl` (default `https://localhost:7055`).
- Configured with developer SSL bypass for local testing.
- Resilient error handling: logs failures and returns empty lists or nulls gracefully without crashing views.

---

## 4. Task Details View Implementation (`/tasks/{id}`)

Clicking "Open →" on any task row navigates to `/tasks/{id}` (e.g. `/tasks/T-1001`).
The view renders real seeded information retrieved from SQL Server via the Web API:
1. **Breadcrumb Bar**: `Dashboard > My Tasks > T-1001`
2. **Page Header**: Task Title, Template Code & Version (`TMP-101`, v1), Target Context (`Ayesha Malik · Grade 7-A · English`), Status Badge (`In Progress`).
3. **Phase Notice Callout**: Explicitly informs the user that evaluation view is functional and interactive rubric scoring / autosave will activate in Phase 5.
4. **Context & Scope Card**:
   - Target Person & Target Type (`Teacher`)
   - Class & Subject (`Grade 7-A · English`)
   - Assigned Coordinator (`Sana Fatima`)
   - School & Campus (`Greenfield Public School · Main Campus`)
   - Timeline (Scheduled & Due Dates)
5. **Criteria Rubric Tree**:
   - Criteria items loaded dynamically (`C1`, `C2`, `C3`, `C7`).
   - Displays Code, Title, Response Type, Scoring Mode, Max Score, and Weight.
   - Child criteria are indented with `.rubric-child`.
   - Seeded responses are populated (e.g. `C1 = Yes`, `C3 = 4`).
6. **Remarks**: Displays recorded evaluator remarks (`Engagement is improving.`).
7. **Action Controls**:
   - `← Back to My Tasks` link to return to `/tasks`.
   - Disabled `Save Draft` and `Submit Assessment` buttons with Phase 5 badges.
8. **404 Handling**: If a non-existent task identifier is requested (`/tasks/NONEXISTENT-999`), the server returns HTTP 404 and renders a styled `NotFound.cshtml` view with a "Return to Dashboard" action.

---

## 5. Automated Verification & Test Coverage

### Test Results
- **EduScope.UnitTests**: 9 tests passing (Score calculation, criteria hierarchy, recurrence).
- **EduScope.IntegrationTests**: 34 tests passing:
  - 5 SQL Server Tenant Isolation tests (verifying tenant query filters and data boundaries).
  - 4 Auth API integration tests (health check, login, JWT validation, `/api/v1/auth/me`).
  - 3 Tasks API integration tests (GET `/api/v1/tasks`, GET `/api/v1/tasks/T-1001`, GET `/api/v1/tasks/NONEXISTENT-999`).
  - 22 MVC Routing integration tests (`GET /` redirect, `/dashboard` 200, `/tasks` 200, `/tasks/T-1001` 200, `/tasks/NONEXISTENT` 404, and all 19 module routes).
- **Total Automated Tests**: **43 tests passing (0 failures)**.

### Live End-to-End Verification
Executed live against running HTTPS endpoints (`https://localhost:7055` and `https://localhost:7172`):
- `GET https://localhost:7055/api/v1/health` -> 200 OK (Healthy).
- `GET https://localhost:7055/api/v1/tasks` -> 200 OK (3 seeded tasks loaded).
- `GET https://localhost:7055/api/v1/tasks/T-1001` -> 200 OK (Task T-1001 details + criteria).
- `GET https://localhost:7172/` -> 302 Found, Redirect to `/dashboard`.
- `GET https://localhost:7172/dashboard` -> 200 OK (Academic Quality Hub).
- `GET https://localhost:7172/tasks` -> 200 OK (Assigned assessment tasks table).
- `GET https://localhost:7172/tasks/T-1001` -> 200 OK (Ayesha Malik details & rubric criteria).
- `GET https://localhost:7172/tasks/NONEXISTENT-999` -> 404 Not Found (Record or Page Not Found).
