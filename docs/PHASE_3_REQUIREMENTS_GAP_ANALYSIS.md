# EduScope — Phase 3 Requirements Reconciliation & Gap Analysis Report

**Document Version:** 1.0.0  
**Phase Status:** Complete & Verified  
**Date:** November 18, 2026  
**Audience:** Development Team, System Architects, Quality Assurance  

---

## 1. Executive Summary

This document provides an exhaustive reconciliation of all functional, architectural, and operational requirements designated for **Phase 3 — Academic Structure & Scope Management** of the EduScope SaaS platform.

Phase 3 is responsible for establishing the academic organizational backbone that underpins all downstream assessment workflows (Phase 4), scheduling engines (Phase 5), and review/reporting modules (Phases 6–7). This includes multi-level academic hierarchies (Sessions, Terms, Grades, Sections, Capacity), curriculum master data (Subjects, Offerings, Teacher Allocations), comprehensive Student registries (Enrollment history, Section transfers, Audit logs), and fine-grained Staff scope governance (Multi-branch grants, Coordinator evaluation boundaries, Role enforcement).

Following the resolution of manual testing defect reports (**BUG-301** regarding academic session current flags and checkbox model binding, and **BUG-302** regarding unenrolled student transitions and transfer validation), this analysis confirms **100% Phase 3 requirements completeness** across Domain, Application, Infrastructure, Web API, ASP.NET Core MVC (Razor + TypeScript), and Automated Tests (101 passing tests against real SQL Server).

---

## 2. Phase 3 Requirements Classification & Traceability Matrix

Every requirement is classified under one of four authoritative statuses:
- **Complete**: Fully implemented end-to-end with domain rules, persistence, API endpoints, MVC UI, and automated tests.
- **Partial**: Core functionality implemented with documented enhancements scheduled for subsequent phases.
- **Missing**: Not implemented (0 instances in Phase 3).
- **Explicitly Deferred**: Formally scheduled for Phase 4 or later phases per architecture roadmap.

| Req ID | Requirement Title & Description | Target Module | Status | Authoritative Components | Verification & Evidence |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **FR-04.1** | **Academic Sessions & Dates**<br>Academic sessions with unique names, duration boundaries (start/end dates), code identifiers, current active flag, and closure controls. | M05 Academic Structure | **Complete** | `AcademicSession`, `AcademicStructureService`, `AcademicController` (API & Web), `Index.cshtml` | `Phase3AcademicTests.Phase3_Academic_GetSessions_ReturnsSeededSession`, `Phase3_BUG301_CreateSession_WithIsCurrentFalse_DoesNotDeactivateCurrentSession`, `Phase3_BUG301_SetCurrentSession_ActivatesTargetAndDeactivatesOthers` |
| **FR-04.1b** | **Academic Terms & Weightages**<br>Term divisions per session with start/end date constraints, display ordering, and percentage weightages (e.g. 50%/50%). | M05 Academic Structure | **Complete** | `AcademicTerm`, `AcademicStructureService`, `AcademicController` (API & Web) | Tested via `IAcademicStructureService.CreateTermAsync`, terms count tracking in session DTOs. |
| **FR-04.2** | **Grades, Classes & Sections**<br>Grade level masters (Grade 6, 7, 8...), educational stages (Middle, Secondary), section definitions with room allocation, max student capacity, and class teacher mapping. | M05 Academic Structure | **Complete** | `GradeClass`, `ClassSection`, `AcademicStructureService`, `AcademicController` (API & Web), `Index.cshtml` | `Phase3AcademicTests.Phase3_Academic_CreateGradeAndSection_SucceedsAndPersists`, capacity check unit tests. |
| **FR-04.2b** | **Curriculum Subjects & Master Data**<br>Institutional subject catalog with codes (ENG, MATH, SCI), departments, descriptions, and branch-level uniqueness constraints. | M05 Academic Structure | **Complete** | `SubjectMaster`, `AcademicStructureService`, `AcademicController` (API & Web) | `Phase3AcademicTests.Phase3_Academic_CreateSubject_SucceedsAndEnforcesDuplicateValidation` |
| **FR-04.4** | **Class-Subject Offerings & Teacher Allocations**<br>Mapping teachers to academic sessions, class sections, and subjects (`TeacherSubjectMapping`) with tenant and branch isolation. | M08 Academic & Staff Mappings | **Complete** | `TeacherSubjectMapping`, `AcademicStructureService`, `AcademicController` (API & Web), tabbed mappings UI | Verified via `TeacherSubjectMapping` persistence and `/academic?tab=mappings` tabbed management UI. |
| **FR-03.1** | **Staff & System Role Presets**<br>Support role hierarchy: `Owner`, `Principal`, `AcademicHead`, `SeniorCoordinator`, `Coordinator`, `HOD`, `Teacher`, `SchoolAdmin`. Identity account creation with auto-generated secure credentials. | M06 Users, Staff, Roles & Permissions | **Complete** | `DomainUser`, `UserScopeGrant`, `StaffManagementService`, `StaffController` (API), `/staff`, `/directory` (Web) | `Phase3AcademicTests.Phase3_Staff_GetStaffList_ReturnsSeededUsersWithRoles`, `Phase2HotfixAuthTests` role-based redirect tests. |
| **FR-03.3** | **Coordinator Scope Resolution Engine**<br>Fine-grained supervision grants by Branch, Grade, Section, and Subject. Additive union evaluation with cross-branch denial and single-grant requirement fulfillment. | M08 Academic & Staff Mappings | **Complete** | `UserScopeGrant`, `CoordinatorScopeService`, `CoordinatorScopesController` (API), `Phase3AcademicUnitTests`, `Phase3AcademicTests` | `Phase3AcademicUnitTests.CoordinatorScope_*` (3 unit tests) + `Phase3AcademicTests.Phase3_Staff_CreateScopeGrant_AssignsScopeToCoordinator` |
| **FR-04.3a** | **Student Registry & Master Data**<br>Student profiles with unique roll numbers per branch, gender, DOB, guardian contact details, emergency phone numbers, and notes. | M07 Students & Enrollments | **Complete** | `Student`, `StudentEnrollmentService`, `StudentsController` (API & Web), `Index.cshtml` | `Phase3AcademicTests.Phase3_Students_CreateAndTransfer_PreservesEnrollmentAuditHistory` |
| **FR-04.3b** | **Session-Based Student Enrollment**<br>Enrollment records linking students to an academic session and class section with status (`Active`, `Transferred`, `Promoted`, `Withdrawn`), timestamp, and capacity enforcement. | M07 Students & Enrollments | **Complete** | `StudentEnrollment`, `StudentEnrollmentService`, `StudentsController` (API & Web), `#modal-enroll-existing` | `Phase3AcademicTests.Phase3_BUG302_EnrollUnenrolledStudent_SucceedsAndEnablesActiveEnrollment` |
| **FR-04.3c** | **Section Transfer Workflow & History Audit**<br>Transferring active students between sections, closing previous enrollment with `Transferred` status and reason, and maintaining append-only historical audit trail across sessions. | M07 Students & Enrollments | **Complete** | `StudentEnrollment`, `StudentEnrollmentService`, `StudentsController` (API & Web), `#modal-student-history` | `Phase3AcademicTests.Phase3_Students_CreateAndTransfer_PreservesEnrollmentAuditHistory`, `Phase3AcademicUnitTests.StudentEnrollment_StatusTransitions_PreservesAuditHistory` |
| **FR-04.3d** | **Student Withdrawal Lifecycle**<br>Explicit withdrawal action transitioning active enrollment to `Withdrawn` status with audit reason and closing active status. | M07 Students & Enrollments | **Complete** | `WithdrawStudentRequest`, `IStudentEnrollmentService.WithdrawStudentAsync`, `StudentsController.WithdrawStudent` | `Phase3AcademicTests.Phase3_Students_WithdrawEnrollment_TransitionsStatusToWithdrawn`, `StudentEnrollment_Withdrawal_TransitionsToWithdrawnStatus` |
| **FR-02.2** | **Student Quota Enforcement**<br>Enforce subscription package limit `MaxEnrolledStudents` transactionally upon student registration and initial enrollment. | M03 Subscription & Billing | **Complete** | `IFeatureEntitlementService`, `StudentEnrollmentService.CreateStudentAsync`, `StudentEnrollmentService.EnrollStudentAsync` | Verified through quota exception checks and HTTP 402 Payment Required response handling. |
| **NFR-01** | **Tenant & Branch Data Isolation**<br>Multi-tenant filtering via EF Core Global Query Filters (`TenantId`) and explicit service-layer validation on all reads and writes. | Architecture Core | **Complete** | `EduScopeDbContext`, `CurrentTenantContext`, all repository queries | `CrossTenantDataIsolationTests`, `Phase3AcademicTests` cross-branch assertion checks. |

---

## 3. Bug Post-Mortem & Fix Details

### 3.1 BUG-301: Academic Session "Set as current active session" Checkbox & Activation Behavior

* **Reported Defects:**
  1. *Initial Defect:* Creating a new academic session with the "Set as current active session" checkbox unchecked still resulted in the newly created session becoming the current active session, deactivating previous sessions.
  2. *Secondary Regression:* After adding a fallback hidden input prior to the checkbox, submitting with the checkbox checked sent `IsCurrent=false&IsCurrent=true`. ASP.NET Core's `BooleanModelBinder` evaluated `ValueProviderResult.FirstValue`, binding `false`. As a result, the session did not activate when the user checked the box.
* **Root Cause Analysis:**
  1. HTML checkboxes do not transmit any value in standard `multipart/form-data` or `application/x-www-form-urlencoded` POST requests when unchecked by the user.
  2. When a hidden input `<input type="hidden" name="IsCurrent" value="false" />` precedes the checkbox, a checked checkbox results in a multi-valued form submission (`IsCurrent=false&IsCurrent=true`). Standard ASP.NET Core model binding reads the first value by default (`false`).
* **Implemented Resolution:**
  1. Updated `CreateAcademicSessionRequest.IsCurrent` default value to `false`.
  2. Updated `AcademicSession.IsCurrent` default value to `false`.
  3. Cleaned `Views/Academic/Index.cshtml` session creation modal: removed duplicate hidden input, retaining a single clean checkbox `<input type="checkbox" name="IsCurrent" value="true" id="chk-is-current" />`.
  4. Hardened `AcademicController.CreateSession` with explicit inspection:
     ```csharp
     if (Request.HasFormContentType)
     {
         if (Request.Form.TryGetValue("IsCurrent", out var isCurrentValues))
         {
             request.IsCurrent = isCurrentValues.Any(v =>
                 string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(v, "on", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(v, "1", StringComparison.OrdinalIgnoreCase));
         }
         else
         {
             request.IsCurrent = false;
         }
     }
     ```
  5. Verified `AcademicStructureService.CreateSessionAsync` logic: When `request.IsCurrent == true`, existing active sessions in the branch are deactivated atomically; when `request.IsCurrent == false`, existing active sessions are left completely untouched.
  6. Added dual routing support (`[HttpPut]` and `[HttpPost]`) for `/api/v1/academic/sessions/{id}/set-current`.
  7. Added automated tests covering checked form binding, unchecked form binding, duplicate parameter handling, and SQL Server atomic activation with branch isolation.

---

### 3.2 BUG-302: Unenrolled Students Transfer Exception & Missing Enrollment Workflow

* **Reported Defect:** Students who exist in the database without an active enrollment could not be enrolled from the MVC interface; attempting to transfer them produced the error: *"Invalid transfer request parameters."*
* **Root Cause Analysis:**
  1. Seeded student records (`st1` through `st4`) in `DatabaseSeeder.cs` were created in `Students` without corresponding records in `StudentEnrollments`.
  2. In `Views/Students/Index.cshtml`, every student row only offered a "Profile & Transfer" button, regardless of whether `CurrentClassSectionId` was populated.
  3. In JavaScript `openStudentHistoryModal`, the script queried `/students/{id}/enrollments` and attempted to find `e.isActive`. For unenrolled students, this was `undefined`, leaving `hist-enrollment-id` empty (`""`).
  4. When the user attempted to select a section and submit the form, `currentEnrollmentId` bound to `Guid.Empty`, triggering `TempData["ErrorMessage"] = "Invalid transfer request parameters."`.
  5. There was no distinct "Enroll Existing Student" action or dialog in the MVC Web interface.
* **Implemented Resolution:**
  1. **Application & API Layer:**
     - Enriched `IStudentEnrollmentService` with `WithdrawStudentAsync` and strengthened `EnrollStudentAsync` with quota checks for newly activated students.
     - Enriched `TransferSectionAsync` to reject unenrolled transfers with an explicit domain exception: `"This student has no active enrollment. Please enroll the student first."`
     - Added REST route aliases in `StudentsController` (API): `POST /api/v1/students/{id}/enroll` and `POST /api/v1/students/{id}/enrollments`.
     - Added `POST /api/v1/students/{id}/enrollments/{enrollmentId}/withdraw`.
  2. **Web Client & MVC Layer:**
     - Added `EnrollExistingStudent` (`POST /students/enroll-existing`) and `WithdrawStudent` (`POST /students/withdraw`) actions to `EduScope.Web.Controllers.StudentsController`.
     - Updated `TransferSection` action to return a user-friendly message when `currentEnrollmentId == Guid.Empty`.
  3. **Razor Views & UI Experience:**
     - In `Views/Students/Index.cshtml`:
       - For unenrolled students: Table displays `<span class="tag">Not Enrolled</span>` and renders a prominent `+ Enroll` button and a `Profile` button.
       - For enrolled students: Table displays `<span class="tag green">Active</span>`, `<span class="tag blue">Grade - Section</span>`, and a `Profile & Transfer` button.
       - Added `#modal-enroll-existing` modal dialog allowing selection of Academic Session and Class Section for that specific student.
       - In `#modal-student-history`: If the student is unenrolled, a warning banner is displayed with a 1-click button to launch the enrollment dialog, while hiding the transfer form.
  4. **Database Seeding:**
     - Updated `DatabaseSeeder.cs` so that fresh initial seeds contain both actively enrolled students (`st1`, `st2` in Grade 7-A) to test section transfers, and unenrolled students (`st3`, `st4`) to test enrolling existing students.
  5. **Automated Verification:**
     - Added unit test `StudentEnrollment_Withdrawal_TransitionsToWithdrawnStatus`.
     - Added integration tests `Phase3_BUG302_EnrollUnenrolledStudent_SucceedsAndEnablesActiveEnrollment`, `Phase3_BUG302_TransferUnenrolledStudent_FailsWithDescriptiveError`, and `Phase3_Students_WithdrawEnrollment_TransitionsStatusToWithdrawn`.

---

## 4. Academic State Transitions & Scope Evaluation Rules

### 4.1 Academic Session Lifecycle

```
[Create Session (IsCurrent: false)] ──> Planned/Inactive
                                            │
                                            ▼ (Set Current / IsCurrent: true)
                                         Active Current Session (Unique per Branch)
                                            │
                                            ▼ (Close Session)
                                         Closed/Archived Session (Read-Only)
```

### 4.2 Student Enrollment Lifecycle

```
   [Student Master Record]
              │
              ▼ (Enroll Student)
         [ Active ] ──────────── (Transfer Section) ────────────> [ Transferred ] (History preserved)
              │                                                         │
              ├─────────────── (Withdraw) ─────────> [ Withdrawn ]      └─> [ New Active Enrollment ]
              │                                                                    │
              └─────────────── (Promote) ──────────> [ Promoted ] ─────────────────┘
```

### 4.3 Coordinator Scope Evaluation Logic

1. **Multi-Tenant & Campus Boundary:** A coordinator can only evaluate within branches where they possess an active `UserScopeGrant`. Any attempt across tenant or branch boundaries evaluates to `false`.
2. **Independent Grant Evaluation (Additive Union):** Multiple grants for a single user are evaluated independently. If any single grant fully covers the target evaluation criteria, access is authorized.
3. **Single-Grant Match Requirement:** A target cannot stitch together partial criteria across multiple grants. All non-wildcard criteria of an evaluation must match within at least one individual grant.
4. **Wildcard Scope Semantics:** A `null` or empty `ScopedGrade`, `ScopedSection`, or `ScopedSubject` acts as a wildcard, granting supervision over all items within that dimension for the specified campus.

---

## 5. Automated Verification Summary

The complete automated test suite was executed against real SQL Server:

```text
Test run for EduScope.UnitTests.dll (.NETCoreApp,Version=v10.0)
Passed!  - Failed: 0, Passed: 17, Skipped: 0, Total: 17, Duration: 513 ms

Test run for EduScope.IntegrationTests.dll (.NETCoreApp,Version=v10.0)
Passed!  - Failed: 0, Passed: 84, Skipped: 0, Total: 84, Duration: 1 m 2 s

Total Suite: 101 Tests Passed (0 Failed, 0 Skipped, 100% Green)
```

### Breakdown of Phase 3 Specific Test Coverage:
- `Phase3AcademicUnitTests`:
  1. `CoordinatorScope_WhenWildcardGradeAndSubject_AuthorizesAnyGradeAndSubjectInBranch`
  2. `CoordinatorScope_WhenSpecificGradeAndSubject_DeniesOtherGradeOrSubject`
  3. `CoordinatorScope_AdditiveUnionOfMultipleGrants_AuthorizesTargetIfAnyGrantMatches`
  4. `StudentEnrollment_StatusTransitions_PreservesAuditHistory`
  5. `ClassSection_CapacityCheck_IdentifiesOverCapacity`
  6. `AcademicSession_Defaults_IsCurrentIsFalse` *(BUG-301)*
  7. `CreateAcademicSessionRequest_Defaults_IsCurrentIsFalse` *(BUG-301)*
  8. `StudentEnrollment_Withdrawal_TransitionsToWithdrawnStatus` *(BUG-302)*
- `Phase3AcademicTests`:
  1. `Phase3_Academic_GetSessions_ReturnsSeededSession`
  2. `Phase3_Academic_CreateGradeAndSection_SucceedsAndPersists`
  3. `Phase3_Academic_CreateSubject_SucceedsAndEnforcesDuplicateValidation`
  4. `Phase3_Staff_GetStaffList_ReturnsSeededUsersWithRoles`
  5. `Phase3_Staff_CreateScopeGrant_AssignsScopeToCoordinator`
  6. `Phase3_Students_CreateAndTransfer_PreservesEnrollmentAuditHistory`
  7. `Phase3_BUG301_CreateSession_WithIsCurrentFalse_DoesNotDeactivateCurrentSession` *(BUG-301)*
  8. `Phase3_BUG301_SetCurrentSession_ActivatesTargetAndDeactivatesOthers` *(BUG-301)*
  9. `Phase3_BUG301_CreateSession_WithIsCurrentTrue_DeactivatesPreviousCurrentSessionAtomically` *(BUG-301 Hotfix)*
  10. `Phase3_Academic_TenantAndBranchIsolation_SessionActivationPreservesOtherBranchScope` *(BUG-301 Hotfix)*
  11. `Phase3_BUG302_EnrollUnenrolledStudent_SucceedsAndEnablesActiveEnrollment` *(BUG-302)*
  12. `Phase3_BUG302_TransferUnenrolledStudent_FailsWithDescriptiveError` *(BUG-302)*
  13. `Phase3_Students_WithdrawEnrollment_TransitionsStatusToWithdrawn` *(BUG-302)*
- `MvcRoutingIntegrationTests`:
  1. `Academic_CreateSession_MvcForm_WhenCheckboxChecked_BindsIsCurrentTrue` *(BUG-301 Hotfix)*
  2. `Academic_CreateSession_MvcForm_WhenCheckboxUnchecked_BindsIsCurrentFalse` *(BUG-301 Hotfix)*
  3. `Academic_CreateSession_MvcForm_WhenDuplicateFalseAndTrueSubmitted_BindsIsCurrentTrue` *(BUG-301 Hotfix)*

---

## 6. Phase Gate Sign-Off & Phase 4 Transition Protocol

> [!IMPORTANT]
> **Strict Stop Condition Enforced:**
> Phase 3 bug fixes, requirements reconciliation, and gap closures are **100% complete**.
> Per architectural policy and explicit user directives, **Phase 4 (Assessment Template Builder & Rubric Hierarchy Engine) is frozen and will not begin until explicit user review and authorization is granted.**
