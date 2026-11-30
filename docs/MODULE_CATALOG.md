# EduScope — Module Catalog (M01 – M24)

This catalog details the 24 functional modules of EduScope, mapping each module to its core responsibilities, user personas, API controllers, and frontend routes.

---

### M01 — Platform Console
- **Purpose**: Global SaaS operations, tenant listing, platform health, global policy management, support access.
- **Audience**: Platform AppAdmin.
- **Key Features**: Tenant provisioning, status toggles (Active/Suspended), tenant lookup, platform audit logging.
- **Primary Routes**: `/admin/tenants`, `/admin/health`, `/api/v1/platform/tenants`.

### M02 — Package & Feature Catalog
- **Purpose**: Define and version SaaS packages, prices, feature allocations, and limits.
- **Audience**: Platform AppAdmin.
- **Key Features**: Package CRUD, tier limits (schools, branches, users, storage, quotas), feature flag assignments, version snapshotting.
- **Primary Routes**: `/admin/packages`, `/api/v1/platform/packages`.

### M03 — Organization Subscription & Billing
- **Purpose**: Subscription management, manual activation, upgrade/downgrade requests, utilization meters.
- **Audience**: Organization Owner, Platform AppAdmin.
- **Key Features**: Current plan summary, usage counters against quotas, subscription history, renewal/upgrade workflows, `IPaymentProvider` integration boundary.
- **Primary Routes**: `/billing/subscription`, `/api/v1/billing/subscriptions`.

### M04 — Organization, School & Branch Management
- **Purpose**: Enterprise organizational hierarchy, campus profiles, school and branch switchers.
- **Audience**: Owner, Principal, Branch Manager.
- **Key Features**: Org profile, School CRUD, Branch CRUD, campus address/contact, logo/branding, active context selector.
- **Primary Routes**: `/tenants`, `/schools`, `/branches`, `/api/v1/organizations`, `/api/v1/schools`, `/api/v1/branches`.

### M05 — Academic Structure
- **Purpose**: Academic sessions, terms, working days, holiday calendars, grades, classes, sections, subjects.
- **Audience**: School Principal, School Admin, Academic Head.
- **Key Features**: Session creator, section manager, subject catalog, class-subject offerings.
- **Primary Routes**: `/academic`, `/api/v1/academic/sessions`, `/api/v1/academic/classes`, `/api/v1/academic/subjects`.

### M06 — Users, Staff, Roles & Permissions
- **Purpose**: User administration, role assignments, staff invitations, branch-scoped role grants.
- **Audience**: Owner, Principal, School Admin.
- **Key Features**: Staff roster, invite workflow, role picker, multi-branch scope assignment, activation toggle.
- **Primary Routes**: `/directory`, `/api/v1/users`, `/api/v1/staff`.

### M07 — Students & Enrollments
- **Purpose**: Student master data, session-based enrollment, class/section rosters, transfers.
- **Audience**: Principal, School Admin, Teachers, Coordinators.
- **Key Features**: Student profile, roll numbers, guardian contact, bulk enrollment, student search.
- **Primary Routes**: `/students`, `/api/v1/students`, `/api/v1/enrollments`.

### M08 — Academic & Staff Mappings
- **Purpose**: Map teachers to class/section/subjects; map coordinators to supervised scopes.
- **Audience**: Principal, Senior Coordinator, Academic Head.
- **Key Features**: Subject teacher allocation, coordinator grade/subject assignments, supervisor relationships.
- **Primary Routes**: `/academic/mappings`, `/api/v1/academic/mappings`.

### M09 — Assessment Template Builder
- **Purpose**: Design, configure, and publish reusable evaluation criteria trees and rubrics.
- **Audience**: Principal, Senior Coordinator, Academic Head.
- **Key Features**: Hierarchical criteria builder (unlimited depth), parent-child relationships, response types (Rating 1–5, Yes/No, %, Marks, Remarks, Evidence), scoring modes (Direct, Derived, Hybrid), clone, immutable version publication.
- **Primary Routes**: `/templates`, `/api/v1/templates`.

### M10 — Teacher Form Builder & Submissions
- **Purpose**: Configure and submit non-coordinator academic progress declarations (syllabus coverage, lesson completion, self-review).
- **Audience**: Teachers (submission), Senior Coordinators / HODs (review).
- **Key Features**: Form template setup, teacher submission screen, coverage trackers, review status.
- **Primary Routes**: `/teacher-forms`, `/api/v1/teacher-forms`.

### M11 — Assignment & Recurrence Engine
- **Purpose**: Schedule coordinator evaluation tasks across targets with automated recurrence.
- **Audience**: Principal, Senior Coordinator.
- **Key Features**: Create assignments, select template + assignee + target scope, recurrence frequency (Daily, Weekly, Monthly, Custom), holiday skipping, auto-due calculation.
- **Primary Routes**: `/assignments`, `/api/v1/assignments`.

### M12 — Task Occurrences, Planner & My Tasks
- **Purpose**: Scheduled evaluation execution list, 7-day calendar planner, status filters.
- **Audience**: Coordinators, Senior Coordinators, Principals.
- **Key Features**: Week calendar view, My Tasks list (Scheduled, In Progress, Submitted, Approved, Returned), bulk navigation, overdue indicators.
- **Primary Routes**: `/tasks`, `/planner`, `/api/v1/tasks`.

### M13 — Assessment Execution
- **Purpose**: Interactive scoring interface for coordinators evaluating teachers, students, or classes.
- **Audience**: Coordinators.
- **Key Features**: Live rubric scoring, student-by-student batch navigation (notebook inspections), draft autosave, mandatory validation, score auto-calculation, evidence upload, final submission.
- **Primary Routes**: `/assessments/execute/{taskId}`, `/api/v1/assessments`.

### M14 — Observations & Teacher Feedback
- **Purpose**: Access released evaluation feedback and record acknowledgements and comments.
- **Audience**: Teachers, Senior Coordinators, Principals.
- **Key Features**: Released observations list, criterion score breakdown, strengths & recommendations, teacher response/acknowledgement.
- **Primary Routes**: `/observations`, `/api/v1/observations`.

### M15 — Review & Approval
- **Purpose**: Review submitted coordinator assessments, verify scores, approve or return with feedback.
- **Audience**: Senior Coordinators, Principals, HODs.
- **Key Features**: Review queue, side-by-side evaluation inspection, one-click Approve, Return with mandatory reason.
- **Primary Routes**: `/reviews`, `/api/v1/reviews`.

### M16 — Corrective Actions
- **Purpose**: Track quality improvement plans and corrective actions arising from observations.
- **Audience**: Teachers, Coordinators, Senior Coordinators, Principals.
- **Key Features**: Action item creation, assignee, severity (High, Med, Low), deadline, progress updates, evidence attachment, closure approval.
- **Primary Routes**: `/actions`, `/api/v1/actions`.

### M17 — Reporting & Document Templates
- **Purpose**: Generate formal, printable, and downloadable monitoring reports across campuses.
- **Audience**: Owners, Principals, Coordinators, Management Viewers.
- **Key Features**: Weekly/monthly coordinator reports, teacher appraisals, notebook inspection summaries, DOCX export, PDF generation, CSV data export.
- **Primary Routes**: `/reports`, `/api/v1/reports`.

### M18 — Analytics & Dashboards
- **Purpose**: Executive dashboards, performance trends, completion rates, cross-school comparisons.
- **Audience**: Owners, Principals, Senior Coordinators.
- **Key Features**: Role-tailored overview cards, area completion bars, score distributions, branch benchmarking.
- **Primary Routes**: `/overview`, `/analytics`, `/api/v1/analytics`.

### M19 — Notifications & Escalations
- **Purpose**: Real-time alerts, review requests, overdue task reminders, subscription limit warnings.
- **Audience**: All users.
- **Key Features**: In-app notification center, read/unread status, badge counts, email dispatch hooks.
- **Primary Routes**: `/notifications`, `/api/v1/notifications`.

### M20 — Evidence & Files
- **Purpose**: Secure management of uploaded inspection photos, documents, and report artifacts.
- **Audience**: All authenticated users with upload/download permissions.
- **Key Features**: Upload validation (MIME, size, quota), safe storage abstraction, signed download streaming.
- **Primary Routes**: `/api/v1/files`.

### M21 — Settings & Policies
- **Purpose**: Configure institution-specific operational parameters.
- **Audience**: Owner, Principal, School Admin.
- **Key Features**: School branding/logo, review policy, lateness tolerance, teacher feedback release rules, time zone.
- **Primary Routes**: `/settings`, `/api/v1/settings`.

### M22 — Audit, Activity & Compliance
- **Purpose**: Immutable activity logging for security, compliance, and dispute resolution.
- **Audience**: PlatformAdmin, Owner, Principal.
- **Key Features**: Timestamped actor activity, entity change tracking, support access auditing, security event logs.
- **Primary Routes**: `/audit`, `/api/v1/audit`.

### M23 — Bulk Import/Export & Onboarding
- **Purpose**: Batch onboarding of students, staff, and classes via CSV/Excel.
- **Audience**: School Admin, PlatformAdmin.
- **Key Features**: CSV template download, validated preview, error highlighting, transactional import.
- **Primary Routes**: `/onboarding/import`, `/api/v1/import`.

### M24 — Mobile API Readiness
- **Purpose**: Optimized, mobile-first endpoints for future Flutter Android/iOS clients.
- **Audience**: Mobile clients, offline sync background services.
- **Key Features**: Lightweight DTOs, cursor pagination, delta synchronization endpoints, token refresh with PKCE compatibility.
- **Primary Routes**: `/api/v1/mobile/...`.
