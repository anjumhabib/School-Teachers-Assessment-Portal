# EduScope — REST API Contracts & Versioning Specification

## 1. API Standards & Versioning

- **Base URL**: `/api/v1/`
- **Format**: JSON (`application/json`)
- **Authentication**: Bearer JWT (Mobile clients) or ASP.NET Core Secure Cookie (MVC Web).
- **Error Standards**: RFC 7807 `ProblemDetails` for all error responses (400, 401, 403, 404, 409, 500).
- **Correlation ID**: Every request/response includes `X-Correlation-ID` header.
- **Tenant Context**: Determined from claims or explicit `X-Branch-Context` header for authorized multi-branch users.

---

## 2. Standard Response Format

### Success Response Envelope:
```json
{
  "success": true,
  "data": { ... },
  "message": "Operation completed successfully.",
  "errors": null,
  "correlationId": "0HN123ABC456"
}
```

### Paginated List Response Envelope:
```json
{
  "success": true,
  "data": {
    "items": [ ... ],
    "pageNumber": 1,
    "pageSize": 25,
    "totalCount": 120,
    "totalPages": 5,
    "hasPreviousPage": false,
    "hasNextPage": true
  },
  "message": null,
  "errors": null,
  "correlationId": "0HN123ABC456"
}
```

### Error Response (ProblemDetails):
```json
{
  "type": "https://eduscope.app/errors/validation-failed",
  "title": "Validation Failed",
  "status": 400,
  "detail": "One or more validation errors occurred.",
  "instance": "/api/v1/assessments/submit",
  "errors": {
    "CriterionResponses[2].NumericScore": [
      "NumericScore is required for criterion C3."
    ]
  },
  "correlationId": "0HN123ABC456"
}
```

---

## 3. Core Endpoint Catalog

### Authentication & Context
- `POST /api/v1/auth/login` — Sign in, issue token / set session cookie.
- `POST /api/v1/auth/refresh` — Refresh token.
- `POST /api/v1/auth/logout` — Revoke token / clear cookie.
- `GET /api/v1/auth/me` — Current user profile, active roles, branch scopes, and entitlements.

### SaaS & Tenancy
- `GET /api/v1/platform/packages` — List available SaaS packages.
- `POST /api/v1/platform/packages` — Create package.
- `GET /api/v1/platform/tenants` — List tenants (Platform Admin).
- `POST /api/v1/platform/tenants` — Provision new tenant organization.
- `GET /api/v1/billing/subscription` — Get current organization subscription & usage.
- `POST /api/v1/billing/change-package` — Request or assign package upgrade.

### Academic Structure & Curriculum
- `GET /api/v1/schools` — List authorized schools.
- `GET /api/v1/branches` — List authorized branches.
- `GET /api/v1/academic/sessions` — Academic sessions list.
- `POST /api/v1/academic/sessions` — Create academic session (`IsCurrent` defaults to false).
- `GET /api/v1/academic/sessions/{id}` — Session details.
- `PUT /api/v1/academic/sessions/{id}` — Update session details.
- `PUT,POST /api/v1/academic/sessions/{id}/set-current` — Set session as active current session for campus.
- `GET /api/v1/academic/grades` — List grades / levels.
- `POST /api/v1/academic/grades` — Create grade.
- `GET /api/v1/academic/sections` — List class sections with capacity and enrollment counts.
- `POST /api/v1/academic/sections` — Create section under grade with room number and capacity.
- `GET /api/v1/academic/subjects` — Institutional subjects catalog.
- `POST /api/v1/academic/subjects` — Register subject.
- `GET /api/v1/academic/mappings` — List teacher-subject offerings.
- `POST /api/v1/academic/mappings` — Assign teacher to class-section subject offering.
- `DELETE /api/v1/academic/mappings/{id}` — Remove teacher offering assignment.

### Staff & Coordinator Scopes
- `GET /api/v1/staff` — List staff members, roles, campus assignments, and active workload counts.
- `GET /api/v1/staff/{userId}` — Get single staff member details, role, and active scope/workload counts.
- `POST /api/v1/staff` — Provision staff user and assign initial branch and role.
- `PUT /api/v1/staff/{userId}` — Update staff profile (`FullName`, `Email`, `PhoneNumber`), Account Role (syncing `UserTenantMemberships` & `AspNetUserRoles` and revoking active sessions without altering `UserScopeGrants`), and status.
- `POST /api/v1/staff/{userId}/activate` — Reactivate a deactivated staff account (`StaffStatusChangeRequest`).
- `POST /api/v1/staff/{userId}/deactivate` — Deactivate a staff account (preserves historical records, revokes active sessions, blocks login, enforces self/last-admin guards).
- `POST /api/v1/staff/{userId}/password-reset/request` — Generate a single-use Identity password reset link/token for an active staff member (`AdminPasswordResetLinkResponse`).
- `POST /api/v1/staff/{userId}/password-reset` — Admin-assisted Identity password reset (`AdminSetPasswordRequest`); enforces password policy and revokes active sessions.
- `POST /api/v1/auth/reset-password` — `[AllowAnonymous]` Complete single-use Identity password reset (`CompletePasswordResetRequest`) and revoke active sessions.
- `POST /api/v1/staff/{userId}/scopes` — Grant scoped supervision rights (Grade, Section, Subject).
- `DELETE /api/v1/staff/scopes/{grantId}` — Revoke supervision grant.
- `GET /api/v1/coordinatorscopes/my` — Get current authenticated coordinator's authorized scopes.
- `GET /api/v1/coordinatorscopes/summary/{userId}` — Get scope summary for specific coordinator.
- `GET /api/v1/coordinatorscopes/check-evaluation` — Real-time validation of evaluation permissions.

### Students & Enrollments
- `GET /api/v1/students` — Student registry query with branch, section, and search filters.
- `GET /api/v1/students/{id}` — Student profile with active enrollment info.
- `POST /api/v1/students` — Register new student with initial section enrollment (checks quota).
- `PUT /api/v1/students/{id}` — Update student profile data.
- `GET /api/v1/students/{id}/enrollments` — Full chronological enrollment history.
- `POST /api/v1/students/{id}/enroll` & `POST /api/v1/students/{id}/enrollments` — Enroll existing student into class section.
- `POST /api/v1/students/{id}/enrollments/{enrollmentId}/transfer` — Transfer active student to target section with audit reason.
- `POST /api/v1/students/{id}/enrollments/{enrollmentId}/withdraw` — Withdraw student enrollment with reason.
- `GET /api/v1/students/sections/{sectionId}/roster` — Class section student roster.

### Assessment Templates & Dynamic Rubrics
- `GET /api/v1/assessment-templates` — List assessment templates (supports filters by schoolId, branchId, templateType).
- `GET /api/v1/assessment-templates/{id}` — Get assessment template details with latest version summary.
- `POST /api/v1/assessment-templates` — Create assessment template with initial draft Version 1.
- `PUT /api/v1/assessment-templates/{id}` — Update assessment template metadata.
- `DELETE /api/v1/assessment-templates/{id}` — Archive assessment template non-destructively (sets `IsActive = false`; marks draft versions archived while preserving published versions as `Published` for historical integrity; inactive templates are blocked from new teacher form assignments).
- `GET /api/v1/assessment-templates/{id}/versions` — List all versions for template.
- `GET /api/v1/assessment-templates/{id}/versions/{versionId}` — Get complete version details with hierarchical criteria tree.
- `GET /api/v1/assessment-templates/{id}/published` — Get current published version of template.
- `POST /api/v1/assessment-templates/{id}/versions/{versionId}/publish` — Atomically publish draft version as immutable.
- `POST /api/v1/assessment-templates/{id}/versions` & `/new-version` — Branch new draft version with cloned criteria hierarchy.
- `POST /api/v1/assessment-templates/{id}/versions/{versionId}/criteria` — Add criterion to draft version (enforces immutability).
- `PUT /api/v1/assessment-templates/{id}/versions/{versionId}/criteria/{criterionId}` — Update criterion in draft version.
- `DELETE /api/v1/assessment-templates/{id}/versions/{versionId}/criteria/{criterionId}` — Delete criterion and its descendants safely.
- `POST /api/v1/assessment-templates/{id}/versions/{versionId}/criteria/{criterionId}/reorder` — Move criterion up or down within siblings.
- `POST /api/v1/assessment-templates/{id}/versions/{versionId}/criteria/{criterionId}/move` — Move criterion to new parent with cycle detection.
- `POST /api/v1/assessment-templates/preview-calculate` — Live score calculation preview with deterministic formulas and N/A normalization.

### Teacher Forms & Progress Declarations
- `GET /api/v1/teacher-forms` — List teacher forms (teachers strictly view own forms; supervisors view branch scope).
- `GET /api/v1/teacher-forms/{id}` — Get teacher form details, questions, and responses.
- `POST /api/v1/teacher-forms/assign` — Assign new form instance to teacher (Supervisor only).
- `PUT /api/v1/teacher-forms/{id}/draft` — Autosave teacher draft responses (Teacher only).
- `POST /api/v1/teacher-forms/{id}/submit` — Submit completed form with required criteria validation (Teacher only).
- `POST /api/v1/teacher-forms/{id}/review` — Review and acknowledge submitted form (Supervisor only).
- `POST /api/v1/attachments/upload` — Upload evidence file attachment (max 10MB, MIME validated).
- `GET /api/v1/attachments/{id}` — Download stored file attachment.

### Coordinator Assignments & Recurrence Schedules (Phase 5)
- `GET /api/v1/assessment-assignments` — List assignment plans with status, frequency, and pagination.
- `POST /api/v1/assessment-assignments` — Create recurring or one-time assignment plan with scope validation and SaaS quota check.
- `GET /api/v1/assessment-assignments/{id}` — Get assignment plan details and generated occurrences.
- `PUT /api/v1/assessment-assignments/{id}` — Update assignment plan.
- `POST /api/v1/assessment-assignments/{id}/pause` — Pause active assignment plan.
- `POST /api/v1/assessment-assignments/{id}/resume` — Resume paused assignment plan.
- `POST /api/v1/assessment-assignments/{id}/reassign` — Reassign plan to a new coordinator.
- `POST /api/v1/assessment-assignments/{id}/close` — Close assignment plan.
- `POST /api/v1/assessment-assignments/{id}/generate-due` — Manually trigger occurrence generation for an assignment plan.
- `POST /api/v1/assessment-schedules/generate-due` — System/batch trigger to generate due task occurrences up to cutoff date across all active plans.
- `GET /api/v1/assessment-schedules/planner` — 7-day academic work planner view.

### Tasks & Assessment Execution (Phase 5)
- `GET /api/v1/tasks` & `GET /api/v1/tasks/my` — Coordinator task list with status/search filtering (Today, Upcoming, Pending, InProgress, Submitted, Returned, Approved, Overdue, All).
- `GET /api/v1/tasks/{id}` — Task details with immutable template version rubric tree and target context.
- `GET /api/v1/assessments` — List executed assessment records with status filters.
- `GET /api/v1/assessments/{id}` — Get active assessment instance and rubric form.
- `POST,PUT /api/v1/assessments/{id}/draft` — Autosave rubric draft responses (strictly preserving numeric 0).
- `POST /api/v1/assessments/{id}/submit` — Submit completed assessment with authoritative server-side score calculation and SaaS quota consumption.
- `POST /api/v1/assessments/{id}/batch-submit` — Batch submit class section student assessments.

### Supervisory Reviews & Quality (Phase 5)
- `GET /api/v1/assessment-reviews` & `GET /api/v1/assessment-reviews/pending` — List submitted assessments awaiting supervisory review.
- `POST /api/v1/assessment-reviews/{id}/approve` — Approve assessment (enforces No Self-Approval).
- `POST /api/v1/assessment-reviews/{id}/return` — Return assessment with mandatory reason.
- `GET /api/v1/observations/my` — Teacher observations list.
- `GET /api/v1/actions` — Corrective actions list.
- `POST /api/v1/actions` — Create corrective action.

### Reports, Dashboards & Documents
- `GET /api/v1/dashboard/summary` — Role-tailored operational dashboard summary (`DashboardSummaryDto`, `Cache-Control: private, no-store`).
- `GET /api/v1/dashboard/analytics` — Role-tailored real-time SQL-backed analytics snapshot (`DashboardAnalyticsDto`: KPIs, assessment status distribution, ScheduledDate cohort completion trend vs approval decision events, coordinator comparison, teacher observation quality, student progress, corrective actions by status & priority, school comparison, teacher forms progress, Needs Attention, authorized filter metadata, and school-local freshness timestamp; `Cache-Control: private, no-store`).
- `GET /api/v1/reports/metadata` — Authorized report choices, schools, campuses, sessions, grades, sections, subjects, and staff filter options (`TSK-701`).
- `GET /api/v1/reports/assessment-summary` — School Assessment Summary KPIs and paged rows (`RPT-701-01`).
- `GET /api/v1/reports/coordinator-workload` — Coordinator Work Summary KPIs and paged coordinator metrics (`RPT-701-02`).
- `GET /api/v1/reports/teacher-observations` — Teacher Observation Summary KPIs and paged rows enforcing `IsReleased` privacy (`RPT-701-03`).
- `GET /api/v1/reports/student-assessments` — Student Assessment Summary KPIs, grade/section breakdown, and paged rows (`RPT-701-04`).
- `GET /api/v1/reports/corrective-actions` — Corrective Actions Summary KPIs and paged rows (`RPT-701-05`).
- `GET /api/v1/reports/school-comparison` — Organization / Multi-School Comparison (`RPT-701-06`).
- `GET /api/v1/reports/export/docx?report={key}&...` — Export full filtered report as native DOCX (`TSK-702`).
- `GET /api/v1/reports/export/pdf?report={key}&...` — Export full filtered report as paginated A4 PDF (`TSK-702`).
- `GET /api/v1/reports/export/csv?report={key}&...` — Export full filtered report as RFC 4180 UTF-8 BOM CSV (`TSK-702`).
