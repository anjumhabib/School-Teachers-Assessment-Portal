# EduScope — School Teacher & Coordinator Assessment App

## Interactive frontend prototype

Open `school_assessment_prototype.html` in a modern web browser. No installation, backend, internet or dependencies are needed. Use the **Demo sign-in screen** button in the sidebar to view the sign-in prototype. The prototype includes 19 navigable module screens, contextual forms and modals, and 23 screenshot previews in the `screenshots/` folder.

All people, school names, assessment scores, and dates are fictional. Data edits persist in the browser through localStorage where supported. The school name, coordinator assignments, and task deadlines are only illustrative.

## Available demo roles

Principal, Senior Coordinator, Coordinator, Teacher, HOD, School Admin, Owner, Management Viewer, Platform Admin. Switch from the dropdown in the top bar; role-specific menus show the screens available to that demo user.

## Prototype modules

1. Overview — role-specific landing dashboards and shortcuts.
2. My Tasks — scheduled, in-progress, submitted, approved, and returned assessment items.
3. Planner — seven-day schedule with links to task details.
4. Assessments — historical assessment records and scoring summaries.
5. Teacher Forms — teacher progress and self-review submissions and review.
6. My Observations — released feedback with acknowledgement.
7. Academic Setup — classes, subjects, sessions, teacher/class mappings.
8. Students & Enrollments — student roster, profiles, and enrollment creation.
9. People & Access — staff, roles, and assignment scope summaries.
10. Assessment Builder — reusable scoring templates, nested parent/child criteria and publishing.
11. Assignments — coordinator, class/subject scope, recurrence and due date.
12. Review & Approve — approve or return submissions with a reason.
13. Corrective Actions — create and update improvement plans.
14. Reports & Documents — date/type filters, report preview, DOCX/CSV, browser Print/PDF.
15. Analytics — sample performance trends and completion.
16. Notifications — system notices and read states.
17. Settings — school name, review policy, late submissions, release policy, reset.
18. Audit Trail — activity history from demo actions.
19. School Tenants — multi-school platform administration.

Additionally: sample sign-in page; role switching; phone preview; new assessment, form, student and staff dialogs; nested rubric entry; reporting exports.

## Try these working workflows

A. **Coordinator assessment + approval:** Switch to Principal or Coordinator → My Tasks → Open a scheduled task → give ratings and answers → Submit for review → switch to Senior Coordinator → Review & Approve → Approve or Return.

B. **Create assignment:** Principal → Assignments → Create assignment → choose template/coordinator/class/frequency/target → Create. The first generated dummy task appears in My Tasks.

C. **Create template:** Principal → Assessment Builder → New template → Edit criteria → add a root item or a nested child criterion → Publish.

D. **Teacher-submitted progress:** Teacher → Teacher Forms → New progress form → Submit. Switch to Senior Coordinator → Teacher Forms → View and mark reviewed.

E. **Reports and documents:** Coordinator or Principal → Reports & Documents → choose report type and period → Generate preview → Download DOCX or CSV, or use Print/PDF.

F. **School setup:** Principal → Academic Setup → Add class; Students & Enrollments → Enroll student; People & Access → Add staff.

G. **Mobile:** Coordinator → Phone Preview → use the hamburger button and bottom navigation. You can also resize your browser to use the responsive layout.

## Prototype scope and limitations

This deliverable is a **working browser-based product demonstration**, not a deployed Android/iOS binary, backend service, school database or complete production system. It demonstrates navigation, sample workflows and simple local updates, not server-side permissions. Role restrictions are visual only and should not be treated as security. Recurring assignments create one example task rather than running a scheduler. Approval workflows, grade calculations and historical template versioning are simplified. Some modules include representative views rather than full CRUD, and analytics contain fictional illustrative values.

The DOCX export produces an actual basic .docx but is **not yet the school's branded, approved report template**; browser printing can be used to Save as PDF. A real implementation needs a backend document service and approved sample school reports.

## Recommended production architecture

Flutter mobile apps + ASP.NET Core Web API + ASP.NET Core MVC web administration + EF Core/SQL Server + background scheduler + secure file storage + scope-based authorization, auditing, reporting, and optional offline synchronization.
