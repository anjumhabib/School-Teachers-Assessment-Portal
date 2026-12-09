# EduScope — Reporting & Document Generation Specification

## 1. Reporting Engine Overview

EduScope provides role-tailored academic and operational reporting across all tiers of the organization hierarchy:

```
Owner / Board (Consolidated Multi-School Comparison)
  └── Principal (School & Branch Performance Summary)
        └── Senior Coordinator / HOD (Subject & Grade Quality Audits)
              └── Coordinator (Individual Task & Teacher Observation Reports)
```

---

## 2. Implemented Live Reports (Phase 7.1 — TSK-701)

Phase 7.1 implements the query-based reporting engine (`IReportingService`, `ReportingService`, `/api/v1/reports/*`, `/reports`) using `AsNoTracking` SQL Server aggregations at the exact entity grain without double-counting:

| Report ID | Report Name | Endpoint | Aggregation Grain | Date Basis | Formats |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **RPT-701-01** | **School Assessment Summary** | `GET /api/v1/reports/assessment-summary` | `TaskOccurrence.Id` & `AssessmentInstance.Id` | `ScheduledDate` (Cohort) | Web UI & JSON (Exports in TSK-702) |
| **RPT-701-02** | **Coordinator Work Summary** | `GET /api/v1/reports/coordinator-workload` | `Coordinator` (`EvaluatorUserId` / `AssigneeUserId`) | `ScheduledDate` (Cohort) | Web UI & JSON (Exports in TSK-702) |
| **RPT-701-03** | **Teacher Observation Summary** | `GET /api/v1/reports/teacher-observations` | `AssessmentInstance.Id` (`TargetType = Teacher`) | `ScheduledDate` (Cohort) | Web UI & JSON (Exports in TSK-702) |
| **RPT-701-04** | **Student Assessment Summary** | `GET /api/v1/reports/student-assessments` | Distinct `StudentId` & `AssessmentInstance.Id` | `ScheduledDate` (Cohort) | Web UI & JSON (Exports in TSK-702) |
| **RPT-701-05** | **Corrective Actions Summary** | `GET /api/v1/reports/corrective-actions` | Distinct `CorrectiveAction.Id` | `DueDate` (School Calendar) | Web UI & JSON (Exports in TSK-702) |
| **RPT-701-06** | **Organization / Multi-School Comparison** | `GET /api/v1/reports/school-comparison` | Authorized `School.Id` | Assessments: `ScheduledDate`; Actions: `CreatedAtUtc` (local TZ window) | Web UI & JSON (Exports in TSK-702) |

### Canonical Metric Definitions (`ReportingMetricsCalculator`)

1. **Completion Rate**: `FinallyApprovedCount / EligibleAssessmentCount * 100` (1 decimal, `AwayFromZero`), returning `null` (`N/A`) when denominator is `0`. Two-Tier Tier 1 (`UnderReview`) is excluded from `Approved`.
2. **Weighted Average Approved Score**: `SUM(Approved.NormalizedPercentage) / COUNT(Approved where NormalizedPercentage != null)` (2 decimals, `AwayFromZero`). Numeric `0.00%` is preserved; All-N/A (`null`) and unapproved instances are excluded; multi-school averages are weighted across instances rather than mean-of-averages.
3. **Overdue Semantics**: Evaluated against school-local today via `SchoolDateTimeHelper`. Assessments are overdue only when `TaskOccurrence.Status != Cancelled`, `AssessmentInstance.Status` is `Draft` or `Returned`, and `DueDate.Date < schoolLocalToday`. Corrective actions are overdue only when not `Closed`, `Resolved`, or `Cancelled` and `DueDate.Date < schoolLocalToday`.
4. **Teacher Observation Privacy**: `IsReleased == false` observations are strictly excluded from Teacher counts, averages, rows, and linked corrective actions. Historical `IsReleased == true` rows with `ReleasedAtUtc == null` never fabricate timestamps.

### Planned Future Reports & Exports (Deferred to TSK-702 / TSK-703)
- **Syllabus Coverage Tracking** (Teacher Forms pacing & analytics — TSK-703).
- **Server-Side Document Export (DOCX, PDF, CSV)** — TSK-702.

---

## 3. Server-Side Export Technologies

1. **DOCX Export**:
   - Generates native `.docx` documents using OpenXML (`DocumentFormat.OpenXml`).
   - Injects school branding, logo, header/footer, signature blocks, rubric scores, and evaluator remarks.
2. **PDF Generation**:
   - High-fidelity paginated PDF generation suitable for official school archives and printing.
3. **CSV / Excel Export**:
   - Clean, normalized tabular data for institutional spreadsheet analysis and board presentations.

---

## 4. Security & Tenant Scoping
- All report queries enforce `TenantId`, `SchoolId`, and `BranchId` parameters.
- Data export endpoints verify the user's role and permission scope before streaming files.
- Downloads are audited in `AuditLog` capturing user ID, report type, filter parameters, and timestamp.

## Academic Session Display & Filtering (`RPT-701-01` & `RPT-701-04`)
- New assignment plans resolve and persist an active open `AcademicSessionId` (either explicitly validated for the authorized tenant/school/branch or defaulted from the campus's single `IsCurrent` session), propagating it to `TaskOccurrence` and `AssessmentInstance` records.
- `RPT-701-01` (`School Assessment Summary`) and `RPT-701-04` (`Student Assessment Summary`) display a **Session** column on detailed rows showing the linked `AcademicSession.Name` (e.g., `2026–2027`) or `Unassigned` when `AcademicSessionId` is `null`.
- Historical records with `AcademicSessionId = NULL` are never inferred as belonging to the current session; they remain visible under **All Sessions** (documented inline beneath the Academic Session filter).
