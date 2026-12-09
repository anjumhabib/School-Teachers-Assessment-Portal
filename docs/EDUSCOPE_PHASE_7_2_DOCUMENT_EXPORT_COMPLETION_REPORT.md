# EduScope — Phase 7.2 Document Export Completion Report (`TSK-702`)

**Status:** `Done — Formally Accepted by Product Owner on December 10, 2026`  
**Branch:** `feature/phase-7-2-document-export` (branched from `main` `94a8a78f57ecd1e863204be42ba64eb0893caf11`)  
**Date:** December 9, 2026  

---

## 1. Architecture Overview

Phase 7.2 implements server-side **DOCX, PDF, and CSV** document export across all six TSK-701 institutional reports while strictly preserving Clean Architecture, tenant/role/scope isolation, and canonical TSK-701 metric definitions:

- **Contracts (`src/EduScope.Contracts/Reports/`)**:
  - `ReportExportContracts.cs`: `ReportExportFormat` (`Docx`, `Pdf`, `Csv`), `ReportExportRequest`, `ReportExportMetadata`, `ReportExportResult`.
  - `ReportContracts.cs`: Added `CanExportDocx`, `CanExportPdf`, `CanExportCsv` to `ReportFilterMetadataDto`.
- **Application (`src/EduScope.Application/`)**:
  - `Interfaces/IReportExportService.cs`: `ExportReportAsync(...)`.
  - `Common/Helpers/ReportExportHelper.cs`: Format & report-key validation, MIME types, safe filename generation (`BuildSafeFileName`), RFC 4180 CSV escaping & formula-injection neutralization (`SanitizeCsvTextCell`), school-local date/time formatting, and audit-filter redaction (`BuildAuditFilterSummary`), with `MaxExportRows = 10_000`.
- **Infrastructure (`src/EduScope.Infrastructure/Services/ReportingExport/`)**:
  - `ReportExportService.cs`: Orchestrates authorization, full-dataset retrieval via `ReportingService.Get*ForExportAsync`, branding resolution, canonical `ReportExportDocumentModel` mapping, rendering, and `AuditLog` persistence.
  - `SchoolBrandingResolver.cs`: Resolves tenant/school/branch header and trusted local logo assets (rejecting external URLs and path traversal; clean text fallback when absent).
  - `ReportDocxRenderer.cs`: Native WordprocessingML (`.docx`) generator using `DocumentFormat.OpenXml` 3.5.1.
  - `ReportPdfRenderer.cs`: Paginated A4 PDF generator using `PDFsharp-MigraDoc` 6.2.0.
  - `ReportCsvRenderer.cs`: UTF-8 with BOM RFC 4180 CSV generator.
- **API & Web MVC**:
  - `EduScope.Api/Controllers/v1/ReportsController.cs`: `GET /api/v1/reports/export/docx`, `/pdf`, `/csv`.
  - `EduScope.Web/Services/IEduScopeApiClient.cs` & `EduScopeApiClient.cs`: Authenticated server-side `ExportReportAsync`.
  - `EduScope.Web/Controllers/ReportsController.cs`: `GET /reports/export` proxy (no bearer tokens exposed to browser JS).
  - `EduScope.Web/Views/Reports/Index.cshtml` & `wwwroot/css/site.css`: Accessible **Export Report** dropdown bound strictly to applied filters.

---

## 2. Supported Report & Format Combinations (18 / 18)

| Report ID | Report Key | DOCX | PDF | CSV |
| :--- | :--- | :---: | :---: | :---: |
| **RPT-701-01** | `assessment-summary` | Yes | Yes | Yes |
| **RPT-701-02** | `coordinator-workload` | Yes | Yes | Yes |
| **RPT-701-03** | `teacher-observations` | Yes | Yes | Yes |
| **RPT-701-04** | `student-assessments` | Yes | Yes | Yes |
| **RPT-701-05** | `corrective-actions` | Yes | Yes | Yes |
| **RPT-701-06** | `school-comparison` | Yes | Yes | Yes |

---

## 3. Export Endpoints & Security Headers

- **API**:
  - `GET /api/v1/reports/export/docx?report={key}&...` (`application/vnd.openxmlformats-officedocument.wordprocessingml.document`)
  - `GET /api/v1/reports/export/pdf?report={key}&...` (`application/pdf`)
  - `GET /api/v1/reports/export/csv?report={key}&...` (`text/csv; charset=utf-8`)
- **MVC Proxy**:
  - `GET /reports/export?report={key}&format={docx|pdf|csv}&...`
- **Security Headers**:
  - `Cache-Control: no-store, no-cache, must-revalidate, private`
  - `Pragma: no-cache`
  - `X-Content-Type-Options: nosniff`
  - `Content-Disposition: attachment; filename=...`

---

## 4. Authorization Rules

`ReportingScopeResolver` & `ReportExportService` enforce **both** report-view authority and format-export authority (`Reports.ExportDOCX`, `Reports.ExportPDF`, `Reports.ExportCSV`):

- **Unauthenticated**: `401 Unauthorized`.
- **PlatformAdmin (no support context)**: `403 Forbidden`.
- **PlatformAdmin (valid support context)**: Allowed within validated support `TenantId`/`SchoolId`/`BranchId` (respects explicit `Reports.Export*` claims if present).
- **Owner / Principal / AcademicHead / SeniorCoordinator / HOD / ManagementViewer (scoped/authorized)**: All 3 formats within authorized scope.
- **Coordinator**: Own `coordinator-workload` and own `corrective-actions` only (`403` on other reports).
- **Teacher**: Own `Approved && IsReleased` `teacher-observations` and own visible `corrective-actions` only (`403` on other reports or forged `teacherId`).
- **SchoolAdmin**: Read-only reporting view (`200` on `/api/v1/reports/*`), export denied (`403 Forbidden`) by default per `ROLE_PERMISSION_MATRIX.md` (`Reports.Export = Read`) unless granted explicit `Reports.Export*` claims.

---

## 5. Shared TSK-701 Data Reuse & Full-Dataset Behavior

- `ReportingService` exposes internal `Get*ForExportAsync(..., maxRows: 10_000, ct)` entry points sharing the exact SQL `AsNoTracking` queries, `ReportingScopeResolver`, `ValidateAndNormalizeFilterAsync`, and `ReportingMetricsCalculator` formulas as TSK-701.
- Exports include **all** matching filtered records (not just the 25 rows on UI page 1), ordered deterministically with `.ThenBy(Id)` tie-breakers.
- Requests exceeding `10,000` rows fail cleanly with `400 Bad Request` and user guidance to narrow date range or filters.

---

## 6. Libraries, Licensing & Deployment

| Purpose | Library | Version | License | Deployment Notes |
| :--- | :--- | :---: | :--- | :--- |
| **DOCX** | `DocumentFormat.OpenXml` | `3.5.1` | MIT | Already in solution; pure managed .NET. |
| **PDF** | `PDFsharp-MigraDoc` | `6.2.0` | MIT | Pure managed .NET; zero native Skia/GDI binaries; IIS/Plesk compatible. Uses `EduScopePdfFontResolver` resolving `Segoe UI` / `Arial` / `Calibri` / `DejaVuSans` from system fonts. |
| **CSV** | Built-in `ReportCsvRenderer` | — | — | Zero external dependency; UTF-8 BOM + RFC 4180. |
| **Test PDF Inspection** | `PdfPig` (test projects only) | `0.1.16` | Apache 2.0 | Used solely in Unit & Integration tests to parse generated PDFs. |

---

## 7. Template Design, CSV Safety & AuditLog

- **DOCX**: A4 landscape, institutional header/footer (`PAGE` of `NUMPAGES`), metadata block, KPI grid, `TableHeader` repeating headers, `CantSplit` data rows, alternating shading, right-aligned numeric cells.
- **PDF**: A4 landscape, intro metadata + KPI grid on page 1 only, repeating column headers (`HeadingFormat = true`), `Page X of Y` footers, wrapped text without clipping.
- **CSV**: UTF-8 with BOM, invariant numeric formatting (`0` preserved, `null` rendered empty), and formula-injection prefixing (`'`) on untrusted text cells starting with `=`, `+`, `-`, `@`, `\t`, `\r`, `\n` (including after leading whitespace).
- **AuditLog**: Successful exports persist `ReportExport.Generated` (tenant, school, branch, user, report key, format, row count, duration, correlation ID, redacted filter summary with `hasSearch: true`) before returning file bytes. Denied/failed exports record `ReportExport.Denied` / `ReportExport.Failed` (best-effort) and never log `ReportExport.Generated`.

---

## 8. Database Migration Status

- **Zero schema changes / zero new migrations required.** Existing `AuditLog` and `School`/`Tenant`/`Branch` schemas were reused directly.
- Protected databases (`EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`) remain `ONLINE` and strictly untouched.

---

## 9. Automated Test & Scale Results

- **Debug & Release Builds**: Clean (`0 warnings, 0 errors`).
- **Unit Tests (`Phase72DocumentExportUnitTests`)**: **121/121 Passing** (76 baseline + 45 new Phase 7.2 tests).
- **Integration Tests (`Phase72DocumentExportIntegrationTests` + `Phase72ReportingWebTests`)**: **283/283 Passing** (276 baseline + 7 new Phase 7.2 SQL Server & MVC Web tests).
- **500-Row Scale Benchmark** (`ScaleBenchmark_500Rows_AllFormats_MeasurePerformanceAndVerifyCounts` on disposable SQL Server DB):
  - All 3 formats generated and verified against 500 seeded records (including multi-page PDF >= 10 pages, 500 DOCX table rows, 501 CSV lines) within **9s** total test execution.

---

## 10. Browser & Visual Verification

- Verified live against `EduScope.Api` (`127.0.0.1:5172`) + `EduScope.Web` (`127.0.0.1:5173`) on disposable `EduScope_IT_P72_Browser_20261209` (dropped after verification):
  - Desktop (`1280px`) & Mobile (`320px`, `375px`, `390px`, `768px`) Export Report menu, zero horizontal overflow, applied-filter preservation, unsaved-edit isolation, DOCX/CSV browser downloads, Coordinator/Teacher/Owner/SchoolAdmin flows, and `403` direct route enforcement.
  - Visual inspection of `p72_export_menu_desktop.png`, `p72_export_mobile_375.png`, and `p72_pdf_page1.png` confirmed clean institutional formatting.
  - *Historical initial finding*: On the local Windows test host prior to IDM removal, Chrome's initial `fetch()` PDF download was intercepted with HTTP `204` by a host-level PDF/download-manager hook (`Invoke-WebRequest` directly against `/reports/export?format=pdf` returned `200 OK`, `61,260` bytes, `application/pdf`). A defensive `204`/empty-blob guard was added in `Index.cshtml` and the download trigger was updated to a native anchor link.
  - **Final post-IDM verification outcome**: **Resolved after IDM removal — actual authenticated browser PDF downloads passed** (`200 OK` / `downloadWillBegin` for `Assessment Summary` `61,261` bytes and `Teacher Observations` `60,275` bytes, `0` console errors, `0` HTTP 500s). See `docs/EDUSCOPE_TSK702_POST_IDM_PDF_DOWNLOAD_VERIFICATION.md`.

---

## 11. Delegated Product Owner Acceptance Matrix (`MT-702-01`..`MT-702-15`)

| Case | Description | Verification Layer | Result |
| :--- | :--- | :--- | :---: |
| **MT-702-01** | Assessment Summary (DOCX, PDF, CSV) | Integration + OpenXML/PdfPig/CSV + Browser | **PASS** |
| **MT-702-02** | Coordinator Work Summary (DOCX, PDF, CSV) | Integration + OpenXML/PdfPig/CSV + Browser | **PASS** |
| **MT-702-03** | Teacher Observation Summary & release privacy | Integration (`Bilal`/`Ayesha`) + Browser | **PASS** |
| **MT-702-04** | Student Assessment Summary & batch accuracy | Integration + OpenXML/PdfPig/CSV + Browser | **PASS** |
| **MT-702-05** | Corrective Actions Summary (no evidence paths) | Integration + OpenXML/PdfPig/CSV | **PASS** |
| **MT-702-06** | Owner Multi-School Comparison weighted totals | Integration + OpenXML/PdfPig/CSV | **PASS** |
| **MT-702-07** | Active filters & full-dataset (>25 rows) export | Integration (65 rows) + Browser | **PASS** |
| **MT-702-08** | Paginated A4 PDF layout & visual inspection | Unit (120 rows) + Integration (500 rows) + Visual PNG | **PASS** |
| **MT-702-09** | Native OpenXML DOCX validity & repeating headers | Unit + Integration (`WordprocessingDocument.Open`) | **PASS** |
| **MT-702-10** | CSV RFC 4180, BOM & formula-injection safety | Unit + Integration + Browser | **PASS** |
| **MT-702-11** | Role, tenant, school, branch & claim isolation | Integration (`SchoolAdmin`, `Coordinator`, `Teacher`, `PlatformAdmin`, `ManagementViewer`) + Web | **PASS** |
| **MT-702-12** | AuditLog (`ReportExport.Generated` / `Denied`) | Integration (SQL Server `AuditLogs` check) | **PASS** |
| **MT-702-13** | Performance & 500-row scale benchmark | Integration (`ScaleBenchmark_500Rows`) | **PASS** |
| **MT-702-14** | Mobile (`320px–1280px`) & browser UI behavior | Headless Chrome CDP (`320`–`1280px`) + Screenshots | **PASS** |
| **MT-702-15** | Earlier-phase regression & protected DB safety | Full 121 Unit + 283 Integration + `sys.databases` check | **PASS** |
