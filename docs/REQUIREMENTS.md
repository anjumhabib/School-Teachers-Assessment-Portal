# EduScope — Functional & Non-Functional Requirements Specification

## 1. Functional Requirements (FR)

### FR-01: Tenancy, Schools, and Branches
- **FR-01.1**: The platform must support multiple tenant organizations. Each organization has its own subscription, billing status, and isolated data.
- **FR-01.2**: Each organization can create and manage multiple Schools.
- **FR-01.3**: Each School must have one or more Branches (Campuses).
- **FR-01.4**: Users are associated with organizations and assigned specific roles and scopes per School/Branch.
- **FR-01.5**: Organization Owners must have consolidated views across all schools and branches with drilldowns to individual campuses.

### FR-02: Packages, Subscriptions, and Entitlements
- **FR-02.1**: Platform AppAdmins must define and maintain SaaS packages with pricing, billing cycles (Monthly/Annual), trial duration, and grace periods.
- **FR-02.2**: Packages must configure hard and soft quotas: max schools, max branches per school, max active users, max teachers, max coordinators, max enrolled students, max storage (GB), max assessments/month.
- **FR-02.3**: Feature flags must enable/disable specific capabilities (e.g., Advanced Rubrics, Approvals Workflow, DOCX/PDF Generation, Custom Branding, Multi-School Comparison).
- **FR-02.4**: Subscriptions must transition across states: `Trial`, `Active`, `PastDue`, `Grace`, `Suspended`, `Cancelled`, `Expired`.
- **FR-02.5**: Quota enforcement must be transactional and thread-safe to prevent race conditions during concurrent additions.

### FR-03: User Management and Authorization
- **FR-03.1**: Support standard role presets: `PlatformAdmin`, `Owner`, `Principal`, `AcademicHead`, `SeniorCoordinator`, `Coordinator`, `HOD`, `Teacher`, `SchoolAdmin`, `ManagementViewer`.
- **FR-03.2**: Fine-grained permissions catalog covering CRUD, Submission, Approval, Export, and Assignment rights.
- **FR-03.3**: Coordinator assignments and visibility must be strictly scoped by Branch, Grade, Section, Subject, and Teacher.
- **FR-03.4**: Teachers can view only released observations concerning themselves and update corrective actions assigned to them.

### FR-04: Academic Structure & Master Data
- **FR-04.1**: Academic Sessions with start/end dates, term divisions, working days, and holiday calendars.
- **FR-04.2**: Grades, Classes, Sections, Subjects, and Class-Subject offerings per Branch.
- **FR-04.3**: Student profiles, roll numbers, guardian info, enrollment history, and section transfers.
- **FR-04.4**: Teacher-to-class/section/subject mappings and coordinator scope mappings with effective dates.

### FR-05: Assessment Template Builder
- **FR-05.1**: Support unlimited hierarchical criteria using `ParentId`. Cycle detection is required.
- **FR-05.2**: Scoring modes: `None/Group`, `Direct`, `Derived` (calculated from children), `Hybrid` (direct score + weighted child scores).
- **FR-05.3**: Response types: Rating (1–5 with customizable labels), Yes/No, Numeric marks, Percentage, Single Choice, Multiple Choice, Remarks, Evidence Upload.
- **FR-05.4**: Criteria configuration: Max score, weight, mandatory/optional, N/A allowed (with optional reason requirement).
- **FR-05.5**: Publishing a template freezes that version (`PublishedVersion`); subsequent edits create drafts.

### FR-06: Task Recurrence & Planning Engine
- **FR-06.1**: Assignments define template, assignee (coordinator), target type, target scope, recurrence pattern, and due date rules.
- **FR-06.2**: Recurrence rules: One-Time, Daily, Weekly, Monthly, Quarterly, or Custom.
- **FR-06.3**: Occurrence generator handles working day calendar checks, holiday avoidance, and idempotency keys to prevent duplicate task generation on restarts.
- **FR-06.4**: Task occurrences support state transitions: `Scheduled` -> `InProgress` -> `Submitted` -> `UnderReview` -> `Approved` / `Returned`.

### FR-07: Assessment Execution & Scoring
- **FR-07.1**: Bulk assessment support: One task occurrence (e.g., Notebook Inspection) can evaluate all students in a section with rapid inline navigation.
- **FR-07.2**: Teacher evaluations support comprehensive criteria scoring with autosave drafts.
- **FR-07.3**: Score calculator deterministically calculates raw marks, normalized percentages, weighted category scores, handling N/A denominators accurately.

### FR-08: Review, Approval & Observations
- **FR-08.1**: Configurable approval workflow (Zero-step, One-step by Senior Coordinator/Principal, or Multi-tier).
- **FR-08.2**: Approvers can Approve or Return with mandatory corrective remarks.
- **FR-08.3**: Approved evaluations trigger observation release according to school visibility policies (Immediate or Post-Approval).
- **FR-08.4**: Corrective actions track owner, priority, deadline, evidence of completion, and closure verification.

### FR-09: Reports & Analytics
- **FR-09.1**: Filtered reports for Coordinator Activity, Teacher Quality, Student Notebook Quality, Syllabus Pacing, Corrective Actions.
- **FR-09.2**: Drilldowns from Organization -> School -> Branch -> Grade -> Section -> Teacher -> Student.
- **FR-09.3**: Export formats: Editable DOCX, Paginated PDF, Excel/CSV.
- **FR-09.4**: Role-specific dashboards and performance trend charts.

---

## 2. Non-Functional Requirements (NFR)

- **NFR-01: Security**: Tenant data isolation at EF Core query filter level and service level. No IDOR vulnerability. Anti-forgery for MVC state mutations. Passwords hashed using ASP.NET Core Identity.
- **NFR-02: Performance**: Sub-200ms API response time for 95% of standard requests. Read queries optimized with `AsNoTracking`, projection DTOs, and composite indexing.
- **NFR-03: Reliability & Concurrency**: Optimistic concurrency (`RowVersion`) on critical entities to prevent lost updates. Idempotent background job execution.
- **NFR-04: Maintainability**: Strict Clean Architecture boundaries (`Domain` -> `Application` -> `Infrastructure` / `Api` / `Web`). Full test coverage of scoring, recurrence, and tenancy.
- **NFR-05: Accessibility & Responsiveness**: Mobile responsive interface matching the visual prototype, supporting both desktop workstations and mobile phones in the field.
