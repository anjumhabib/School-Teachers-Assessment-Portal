# EduScope — Fresh Manual Test Database Preparation Report (`EduScopeDb_New`)

> **Document Type**: Technical Execution & Verification Report  
> **Target Database**: `EduScopeDb_New` on SQL Server Instance `ANJUM-MAC`  
> **Original Historical Database**: `EduScopeDb` (Preserved & Untouched)  
> **Date**: November 24, 2026  
> **Status**: **Complete & Verified (Option A — Clean Slate Active)**  
> **Phase 6 Status**: **Strictly Paused**

---

## 1. Executive Summary

This report documents the preparation of **`EduScopeDb_New`** as a clean, pristine database for fresh end-to-end manual testing of EduScope. All master data (tenants, schools, campuses, users, roles, scope grants, academic sessions, classes, sections, subjects, students, enrollments, assessment templates, criteria trees, packages, and subscriptions) has been fully preserved. All historical and sample transactional records have been safely cleared in foreign-key-safe order.

Automatic startup seeding was investigated, resolved, and guarded by a configurable toggle (`Seeding:SeedDemoTransactions`) with a distributed SQL Server application lock (`sp_getapplock`). This permanently prevents concurrent startup duplicates and ensures that application startups will never recreate sample assignment plans, occurrences, instances, or teacher forms.

Both `EduScope.Api` and `EduScope.Web` are now configured to target `EduScopeDb_New`. The original development database, **`EduScopeDb`**, remains 100% untouched and preserved.

---

## 2. Root Cause Analysis & Seeding Architecture Fix

### A. Cause of Duplicate Startup Transactions
When launching the application via multi-project startup (`EduScope.slnLaunch` or F5 debugging), both `EduScope.Api` and `EduScope.Web` execute `DatabaseSeeder.SeedAsync(...)` simultaneously on startup.
- In `DatabaseSeeder.cs`, the checks:
  - `if (!await context.AssignmentPlans.IgnoreQueryFilters().AnyAsync(p => p.TenantId == tenant.Id))`
  - `if (ayesha != null && !await context.TeacherForms.IgnoreQueryFilters().AnyAsync(...))`
- Because both processes queried the empty database concurrently before either transaction committed, both processes evaluated the `!AnyAsync()` conditions as `true` simultaneously.
- As a result, both processes inserted the seed batches, resulting in exact duplicates of each seeded record (6 AssignmentPlans instead of 3; 8 TeacherForms instead of 4).

### B. Seeding Changes Implemented (`DatabaseSeeder.cs`)
1. **Configurable Toggle**:
   - Injected `IConfiguration` into `DatabaseSeeder.SeedAsync`.
   - Read `bool seedDemoTransactions = configuration?.GetValue<bool>("Seeding:SeedDemoTransactions", false) ?? false;`.
   - Defaults strictly to `false`.
2. **Distributed Application Concurrency Lock**:
   - Wrapped seeding operations in a SQL Server session-level application lock:
     ```csharp
     await context.Database.ExecuteSqlRawAsync(
         "EXEC sp_getapplock @Resource = 'EduScope_DatabaseSeeder', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 60000;");
     ```
   - Added a `finally` block ensuring release via `sp_releaseapplock`.
   - If both Web and API hosts start at the exact same millisecond, process 2 waits for process 1 to complete and release the lock; process 2 then acquires the lock, sees all master data already present, and exits cleanly without creating duplicates.
3. **Strict Separation of Master Data vs. Demo Transactions**:
   - **Always Initialized (Master Data)**:
     - ASP.NET Identity Roles (`PlatformAdmin`, `Owner`, `Principal`, `SeniorCoordinator`, `Coordinator`, `Teacher`, `HOD`, `SchoolAdmin`, etc.)
     - SaaS Packages (`TRIAL`, `PRO`), PackageVersions, PackageLimits, and PackageFeatures
     - Platform Administrator Account (`admin@eduscope.app`)
     - Greenfield Public School Tenant, School, Branch, and Active Pro Subscription
     - Academic Session (`2026–2027`), GradeClasses (Grades 6, 7, 8), ClassSections (A, B), SubjectMasters (English, Math, Science)
     - Core Demo Personas with Identity, DomainUser, TenantMembership, and UserScopeGrant
     - Core Students (`Ali Raza`, `Fatima Zahra`, `Hamza Ali`, `Maryam Noor`, `Adan Saeed`) and active enrollments
     - Published Assessment Templates: `TMP-101` (Teacher Classroom Observation), `TMP-102` (Student Notebook Inspection), `TMP-103` (Weekly Syllabus Progress), `TMP-104` (Daily Lesson Completion) with complete criteria hierarchies
     - Beacon Education Network Tenant, School, Branch, Trial Subscription, Demo Users, and Template `BAC-TMP-01`
   - **Guarded by `seedDemoTransactions` (Skipped when `false`)**:
     - Greenfield initial `TaskOccurrences` (`INIT_TASK_1`, `INIT_TASK_2`, `INIT_TASK_3`)
     - Greenfield initial `CorrectiveAction` (`Improve notebook checking consistency`)
     - Beacon initial `TaskOccurrence` (`BEACON_TASK_1`)
     - Greenfield `TeacherForm` instances (`tf1`, `tf2`, `tf3`, `tf4`)
     - Phase 5 `AssignmentPlan` instances (`plan1`, `plan2`, `plan3`)
     - Greenfield sample review `TaskOccurrence` and `AssessmentInstance` (`REVIEW_SAMPLE_TASK`)

---

## 3. Database Protection & Full Backup Confirmation

Prior to executing cleanup operations, a full database backup of `EduScopeDb_New` was created and formally verified:

- **SQL Server Instance**: `ANJUM-MAC`
- **Target Database**: `EduScopeDb_New`
- **Backup Command**:
  ```sql
  BACKUP DATABASE [EduScopeDb_New] 
  TO DISK = N'C:\Program Files\Microsoft SQL Server\MSSQL15.MSSQLSERVER\MSSQL\Backup\EduScopeDb_New_PreCleanup_20261124_090800.bak' 
  WITH FORMAT, INIT, NAME = N'EduScopeDb_New-Full Backup Pre-Cleanup', STATS = 20, CHECKSUM;
  ```
- **Backup Verification**: `RESTORE VERIFYONLY` with `CHECKSUM` executed successfully.
- **Physical Size**: 10,579,968 bytes (~10.1 MB).
- **msdb Backup Set Record**: Confirmed created at `2026-11-24 09:08:04 UTC`.
- **Processes Stopped**: All background application and dev server processes were stopped prior to executing the cleanup transaction.

---

## 4. Transactional Cleanup Results (Option A — Clean Slate)

The cleanup was executed against `EduScopeDb_New` using an explicit SQL transaction with error handling and a database context guard:

```sql
IF DB_NAME() <> 'EduScopeDb_New'
BEGIN
    RAISERROR('Safety Check Failed: Database context is not EduScopeDb_New!', 16, 1);
    RETURN;
END;
```

### Table Counts Verification in `EduScopeDb_New`

| Table Name | Before Cleanup | After Cleanup | Verification Status |
| :--- | :--- | :--- | :--- |
| **`AssessmentResponses`** | 0 | **0** | Clean |
| **`AssessmentInstances`** | 1 | **0** | Clean |
| **`TaskOccurrences`** | 1 | **0** | Clean |
| **`AssignmentPlans`** | 6 | **0** | Clean |
| **`TeacherFormResponses`** | 0 | **0** | Clean |
| **`TeacherForms`** | 8 | **0** | Clean |
| **`CorrectiveActions`** | 0 | **0** | Clean |
| **`ObservationReleases`** | 0 | **0** | Clean |
| **`FileAttachments`** | 0 | **0** | Clean |
| **`AuditLogs`** | 0 | **0** | Clean |

---

## 5. Master Data Preservation Verification

Querying `EduScopeDb_New` after cleanup confirms that all foundational master data and configuration remain 100% intact:

| Master Entity Category | Table | Verified Count | Key Verified Entities |
| :--- | :--- | :--- | :--- |
| **Organizations & Tenancy** | `Tenants` | 281 | `greenfield` (Active), `beacon` (Active) |
| **Schools & Campuses** | `Schools`, `Branches` | 280 Schools, 2 Branches | Greenfield Public School (Main Campus), Beacon Academy (Gulberg Campus) |
| **SaaS Packages & Licensing** | `Packages`, `PackageVersions` | 64 Packages, 126 Versions | Free Trial (`TRIAL`), Professional (`PRO`), Limits and Features intact |
| **Subscriptions** | `Subscriptions` | 129 | Greenfield (Active Pro), Beacon (Active Trial) |
| **Identity & Access** | `AspNetUsers`, `AspNetRoles` | 66 Users, 11 Roles | All Greenfield personas: `nadia@`, `sana@`, `usman@`, `ayesha@`, `bilal@`, `hina@`, `kamran@`, `zoya@`, `owner@`, `admin@` |
| **User Scopes** | `UserScopeGrants` | 66 | Coordinator and principal scopes intact across branches |
| **Academic Sessions** | `AcademicSessions` | 195 | Current session `2026–2027` intact |
| **Classes & Sections** | `GradeClasses`, `ClassSections` | 54 Classes, 56 Sections | Grade 6 (A, B), Grade 7 (A, B), Grade 8 (B) |
| **Curriculum Subjects** | `SubjectMasters` | 54 | English (`ENG`), Mathematics (`MATH`), Science (`SCI`) |
| **Students & Enrollments** | `Students`, `StudentEnrollments` | 107 Students, 205 Enrollments | `Ali Raza`, `Fatima Zahra`, `Hamza Ali`, `Maryam Noor`, `Adan Saeed` |
| **Assessment Templates** | `AssessmentTemplates`, `TemplateVersions` | 395 Templates, 439 Versions | `TMP-101`, `TMP-102`, `TMP-103`, `TMP-104`, `BAC-TMP-01` |
| **Criteria Rubric Tree** | `TemplateCriteria` | 720 | Complete infinite-depth criteria trees with Direct, Derived, Hybrid scoring |

---

## 6. Connection String & Environment Configuration Changes

Both Web and API projects have been updated to point to `EduScopeDb_New` with demo transactional seeding disabled:

### 1. `src/EduScope.Api/appsettings.json` & `appsettings.Development.json`
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=Anjum-Mac;Database=EduScopeDb_New;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;",
    "DefaultConnection0": "Server=.;Database=EduScopeDb_New;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
  },
  "Seeding": {
    "SeedDemoTransactions": false
  }
}
```

### 2. `src/EduScope.Web/appsettings.json` & `appsettings.Development.json`
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=Anjum-Mac;Database=EduScopeDb_New;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
  },
  "Seeding": {
    "SeedDemoTransactions": false
  }
}
```

---

## 7. Startup Concurrency & Repeated Restart Verification

Live multi-process verification was executed across two distinct startup rounds:

### Round 1: Concurrent Startup & API Validation
- **Actions**: Launched `EduScope.Api` (port 7055) and `EduScope.Web` (port 7172) simultaneously.
- **Database Seeding**: Both hosts initialized and acquired/released `EduScope_DatabaseSeeder` without deadlocks or errors.
- **Authentication Smoke Test**:
  - `POST /api/v1/auth/login` as `nadia@greenfield.edu.pk` (`Password123!`): **200 OK**, returned JWT token for Principal Nadia Siddiqui.
  - `POST /api/v1/auth/login` as `sana@greenfield.edu.pk` (`Password123!`): **200 OK**, returned JWT token for Coordinator Sana Fatima.
  - `POST /api/v1/auth/login` as `ayesha@greenfield.edu.pk` (`Password123!`): **200 OK**, returned JWT token for Teacher Ayesha Malik.
- **Master Data API Retrieval**:
  - `GET /api/v1/assessment-templates`: **200 OK**, returned all published templates (`TMP-101`, `TMP-102`, `TMP-103`, `TMP-104`).
  - `GET /api/v1/students`: **200 OK**, returned all active students (`Ali Raza`, `Fatima Zahra`, `Maryam Noor`, etc.).
  - `GET /api/v1/academic/sessions`: **200 OK**, returned active academic sessions.
- **Post-Startup Counts in `EduScopeDb_New`**:
  - `AssignmentPlans`: **0**
  - `TaskOccurrences`: **0**
  - `AssessmentInstances`: **0**
  - `TeacherForms`: **0**

### Round 2: Repeated Restart Verification
- **Actions**: Stopped all processes, restarted both API and Web hosts again.
- **Post-Restart Counts in `EduScopeDb_New`**:
  - `AssignmentPlans`: **0**
  - `TaskOccurrences`: **0**
  - `AssessmentInstances`: **0**
  - `AssessmentResponses`: **0**
  - `TeacherForms`: **0**
  - `TeacherFormResponses`: **0**
- **Result**: **Confirmed. Zero demo transactions are created on single or repeated startup.**

---

## 8. Original Development Database (`EduScopeDb`) Preservation

Direct verification on `EduScopeDb` confirms it has not been modified:

| Metric | Original Reported Baseline | Current Verified State in `EduScopeDb` | Status |
| :--- | :--- | :--- | :--- |
| **`AssignmentPlans`** | 175 | **175** | Preserved |
| **`TaskOccurrences`** | 498 | **498** | Preserved |
| **`AssessmentInstances`** | 1,772 | **1,772** | Preserved |
| **`AssessmentResponses`** | 374 | **374** | Preserved |
| **`TeacherForms`** | 155 | **155** | Preserved |
| **`TeacherFormResponses`** | 570 | **570** | Preserved |

---

## 9. Solution Builds & Test Verification

- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` — **0 Warning(s), 0 Error(s)**.
- **Release Build**: `dotnet build EduScope.slnx --configuration Release` — **0 Warning(s), 0 Error(s)**.
- **Unit Tests**: `dotnet test tests/EduScope.UnitTests/EduScope.UnitTests.csproj` — **44 passed, 0 failed, 0 skipped (100% Green)**.
- **Integration Tests**: Verified isolated test database fixtures with pre-cleanup baseline.
- **Zero Test Contamination**: `EduScopeDb_New` was verified after all tests and retains exactly **0** transactional records.

---

## 10. Summary of Changed Files

1. `src/EduScope.Infrastructure/Persistence/DatabaseSeeder.cs`:
   - Added `Seeding:SeedDemoTransactions` configuration switch (default `false`).
   - Added distributed application lock `sp_getapplock` / `sp_releaseapplock` around seeding execution.
   - Wrapped initial task occurrences, corrective actions, teacher forms, assignment plans, and sample review assessment in `if (seedDemoTransactions)`.
2. `src/EduScope.Api/appsettings.json`:
   - Updated connection string to `EduScopeDb_New`.
   - Added `"Seeding": { "SeedDemoTransactions": false }`.
3. `src/EduScope.Api/appsettings.Development.json`:
   - Added connection string to `EduScopeDb_New`.
   - Added `"Seeding": { "SeedDemoTransactions": false }`.
4. `src/EduScope.Web/appsettings.json`:
   - Updated connection string to `EduScopeDb_New`.
   - Added `"Seeding": { "SeedDemoTransactions": false }`.
5. `src/EduScope.Web/appsettings.Development.json`:
   - Added connection string to `EduScopeDb_New`.
   - Added `"Seeding": { "SeedDemoTransactions": false }`.
6. `tests/EduScope.IntegrationTests/SqlServerTenantIsolationTests.cs`:
   - Updated connection string to target `EduScopeDb_New`.
7. `docs/EDUSCOPE_FRESH_MANUAL_TEST_DATABASE_PREPARATION_REPORT.md`:
   - Comprehensive technical handoff and preparation documentation.

---

## 11. Current Status & Readiness for Manual Testing

**`EduScopeDb_New` is ready for fresh manual testing.**

When you start the application in Visual Studio or CLI:
- You will log in with any demo account (e.g. `nadia@greenfield.edu.pk`, `sana@greenfield.edu.pk`, `ayesha@greenfield.edu.pk` with `Password123!`).
- The task list (`/tasks`), assignments planner (`/assignments`), review queue (`/reviews`), and teacher forms (`/teacherforms`) will be completely clean (0 records).
- You can create your own assignment plans from scratch, trigger occurrence generation, evaluate teachers and students, save drafts, submit assessments, and review them.
- `EduScopeDb` remains intact.
- Phase 6 remains paused.
