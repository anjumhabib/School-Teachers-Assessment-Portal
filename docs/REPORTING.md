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

### Dashboards & Real-Time Analytics (Phase 7.3 — TSK-703)
- **Endpoint**: `GET /api/v1/dashboard/analytics` (plus preserved `GET /api/v1/dashboard/summary`), served with `Cache-Control: private, no-store, no-cache, must-revalidate` and zero cross-user shared caching.
- **Canonical Metric & Scope Reuse**: Reuses `ReportingScopeResolver`, `ReportingMetricsCalculator`, `ReportingService` scoped query builders, and `SchoolDateTimeHelper` across all dashboard modules:
  - Assessment Status Distribution (separating `Not Started`, `In Progress`, `Submitted — Awaiting Review`, `Under Review — Awaiting Final Approval`, `Returned`, `Finally Approved`, plus parent `TaskOccurrence` counts).
  - Assessment Completion Trend (`ScheduledDate` cohort completion rate in monthly/weekly buckets, strictly separated from `AssessmentApprovalHistory.DecidedAtUtc` approval decision events).
  - Coordinator Workload Comparison, Teacher Observation Quality (enforcing `Approved && IsReleased` confidentiality for Teachers), Student Assessment Progress (`DistinctStudentsAssessed` vs `AssessmentCount`), Corrective Actions (status + priority breakdown), and Owner School Comparison.
- **Teacher Forms / Syllabus Progress Scope Limitation**:
  - `TeacherForm` currently stores checklist/narrative responses and a manual scalar `CoveragePercentage` field (no structured curriculum-unit domain model). Therefore, TSK-703 surfaces accurate Teacher Form assignment, draft/submitted/reviewed, overdue-draft, and submission-rate metrics (`HasStructuredSyllabusData = false`), and does **not** invent syllabus coverage percentages from free-form text. Advanced syllabus attainment remains deferred.

---

## 3. Server-Side Export Technologies (Phase 7.2 — TSK-702)

All 6 reports (`RPT-701-01` through `RPT-701-06`) support server-side export in **DOCX**, **PDF**, and **CSV** (18 total combinations), reusing the exact TSK-701 queries, KPIs, filters, and scope rules with bounded full-dataset retrieval (`MaxExportRows = 10,000`, deterministic ordering):

1. **DOCX Export (`DocumentFormat.OpenXml` 3.5.1)**:
   - Generates native `.docx` OpenXML packages with A4 landscape layout, institutional school/campus header, `PAGE`/`NUMPAGES` footer, KPI summary grid, `TableHeader` repeating table headers, and `CantSplit` data rows.
   - Embeds trusted local school logos when configured; falls back cleanly to a text-based institutional header without outbound HTTP requests.
2. **PDF Generation (`PDFsharp-MigraDoc` 6.2.0 — MIT License)**:
   - Pure managed .NET (no native Skia/GDI dependencies; IIS/Plesk compatible) generating paginated A4 landscape PDFs with repeating table headers, `Page X of Y` footers, school-local timestamps, and non-clipped wrapped cells.
3. **CSV Export (RFC 4180 + UTF-8 BOM)**:
   - Clean, normalized tabular data with invariant numeric formatting (`0` preserved, `null` rendered empty), UTF-8 BOM for Excel interoperability, and spreadsheet formula-injection neutralization (`'=` / `'+'` / `'-'` / `'@'` prefixing on untrusted text cells).
4. **Export Security & Auditing**:
   - Enforces both report visibility and format-level export authority (`Reports.ExportDOCX`, `Reports.ExportPDF`, `Reports.ExportCSV`; `SchoolAdmin` is read-only by default).
   - Records `ReportExport.Generated` and `ReportExport.Denied` / `ReportExport.Failed` entries in `AuditLog` with correlation ID, row count, duration, and redacted filter metadata.

---

## 4. Security & Tenant Scoping
- All report queries enforce `TenantId`, `SchoolId`, and `BranchId` parameters.
- Data export endpoints verify the user's role and permission scope before streaming files.
- Downloads are audited in `AuditLog` capturing user ID, report type, filter parameters, and timestamp.

## Academic Session Display & Filtering (`RPT-701-01` & `RPT-701-04`)
- New assignment plans resolve and persist an active open `AcademicSessionId` (either explicitly validated for the authorized tenant/school/branch or defaulted from the campus's single `IsCurrent` session), propagating it to `TaskOccurrence` and `AssessmentInstance` records.
- `RPT-701-01` (`School Assessment Summary`) and `RPT-701-04` (`Student Assessment Summary`) display a **Session** column on detailed rows showing the linked `AcademicSession.Name` (e.g., `2026–2027`) or `Unassigned` when `AcademicSessionId` is `null`.
- Historical records with `AcademicSessionId = NULL` are never inferred as belonging to the current session; they remain visible under **All Sessions** (documented inline beneath the Academic Session filter).
