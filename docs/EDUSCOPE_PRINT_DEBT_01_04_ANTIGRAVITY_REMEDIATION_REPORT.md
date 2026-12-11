# EduScope — PRINT-DEBT-01 through PRINT-DEBT-04: Security, Printing & PDF Remediation Report

- **Branch**: `feature/print-debt-01-04-final-print-refinement`
- **Starting Feature SHA**: `edc667f3e0f877c70fd637b482bd53dd343536db`
- **Accepted `main` Baseline**: `182744294a98998d66a9b6a48084c379efd6ed6e`
- **Status**: **InReview — Awaiting Product Owner & Codex Acceptance Audit**
- **Database Safety**: Zero schema migrations. Protected databases (`EduScopeDb`, `EduScopeDb_New`, `EduScope_IT_20261130_074913_77806c05`) verified `ONLINE` and strictly untouched.

---

## 1. Root Causes & Fixes (`F-PRINT-01` through `F-PRINT-07`)

| Finding | Root Cause | Remediation | Status |
| :--- | :--- | :--- | :--- |
| **F-PRINT-01** | `#live-score-badge` remained printable and initial Razor markup fell back to `task.ScorePercentage`; client null branch omitted `Qualitative (Unscored)`. | Marked `#live-score-badge` with `no-print`; removed `task.ScorePercentage` fallback; passed `hasScoredCriteria` to JS `syncPrintHeaderAndReview()` so persisted instance score is the sole print source, preserving `0%` vs `null` vs `Qualitative (Unscored)`. | **PASS** |
| **F-PRINT-02** | `.grid { display: block !important; }` in `@media print` had the same specificity as `.no-print` and came later, defeating `.no-print` on the sidebar (`Assignment Details`); operational callouts lacked `no-print`; `#callout-submitted-title` kept stale text on student switch. | Moved `.no-print` / `.grid.no-print` / `.callout.no-print` rules after `.grid` reset with higher specificity; added `no-print` to all operational callouts and `#fullpage-approval-history-card`; updated `#callout-submitted-title` in `updateUIForStudentState()`. | **PASS** |
| **F-PRINT-03** | TempData alert callouts, `#validation-summary-box`, and active `#toast` lacked effective `@media print` exclusions. | Added `no-print print-transient` to TempData alerts, `#action-alert`, and `#validation-summary-box` in `Tasks/Details.cshtml` and `Observations/Details.cshtml`, and added `body #toast, body .toast, body .print-transient { display: none !important; }` in `site.css`. | **PASS** |
| **F-PRINT-04** | Blank mode did not change `.print-doc-kicker`, left `#current-target-name` visible in `#rubric-header-title`, and left `#fullpage-approval-history-card` and `Assignment Details` printable. | Added `BLANK ASSESSMENT RUBRIC` kicker (`.print-blank-only`), wrapped `#current-target-name` and student/roll values in `.print-hide-when-blank` with blank write-in lines, and suppressed all status, history, response, and attachment elements in `body.print-blank`. | **PASS** |
| **F-PRINT-05** | Native `<input type="file">`, `<select>`, `<input type="date">`, radio pills, N/A checkboxes, and `<details>` toggle printed directly. | Hid interactive controls inside `.criterion-input-container` and `.rubric-na-label` in `@media print`; added non-interactive `.print-criterion-answer` in `_TaskCriterionItem.cshtml` synced via `syncPrintCriterionAnswers()`. | **PASS** |
| **F-PRINT-06** | `Views/Observations/Details.cshtml` called `window.print()` on the interactive feedback page, printing `#acknowledgement-form-card` and lacking a dedicated print header/signature block. | Added dedicated `.print-only` `TEACHER CLASSROOM OBSERVATION SHEET` header, approval/release banner, supervisor-only decision summary, and 3-column signature block; marked `.page-head`, `.grid.cols4`, TempData alerts, `#acknowledgement-form-card`, and `<details>` as `no-print`. | **PASS** |
| **F-PRINT-07** | `.print-only { display: block !important; }` overrode `.print-signature-grid { display: grid; }` and `.print-meta-grid`. | Added `.print-only.print-meta-grid, .print-only.print-signature-grid { display: grid !important; }`; verified A4 geometry (`595.92 × 841.92 pt`), 3-column signature alignment, wrapped long notes/remarks, `phone-mode`, and `375px` output via PdfPig and PNG page renders. | **PASS** |

Additional security & infrastructure hardening:
- **`AssessmentExecutionService.GetTaskDetailsAsync`**: Explicitly rejects forged or cross-occurrence `instanceId` queries (`404 NotFound`) instead of falling back to an in-occurrence default.
- **`TestDatabaseManager.EnsureInitializedAsync`**: Checks `SELECT COUNT(1) FROM sys.databases WHERE name = @dbName` before `CREATE DATABASE` and registers `RunOwnershipTracker` only after confirming fresh creation (fail-closed on name collision).

---

## 2. Files Changed

- `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs`
- `src/EduScope.Web/Views/Tasks/Details.cshtml`
- `src/EduScope.Web/Views/Tasks/_TaskCriterionItem.cshtml`
- `src/EduScope.Web/Views/Observations/Details.cshtml`
- `src/EduScope.Web/wwwroot/css/site.css`
- `tests/EduScope.IntegrationTests/Infrastructure/TestDatabaseManager.cs`
- `tests/EduScope.UnitTests/PrintDebtMetadataUnitTests.cs`
- `tests/EduScope.IntegrationTests/PrintDebt01To04IntegrationTests.cs`
- `TASKS.md`, `PROGRESS.md`, `CHANGELOG.md`

---

## 3. Verification & Evidence

- **Debug Build**: `dotnet build EduScope.slnx --configuration Debug` → **0 Errors** (`18` pre-existing NuGet `NU1902`/`NU1903` advisories; `0` compiler errors).
- **Release Build**: `dotnet build EduScope.slnx --configuration Release` → **0 Errors**.
- **Unit Tests**: **148/148 Passed** (`0` failed, `0` skipped).
- **SQL Server Integration Tests**: **306/306 Passed** (`0` failed, `0` skipped) on disposable `EduScope_IT_*` databases via `Microsoft.Data.SqlClient` (`TrustServerCertificate=True`; no ODBC 17 dependency).
- **Authenticated Chrome Print-to-PDF (8/8 Passed)**:
  - `artifacts/print-debt-01-04-antigravity-remediation/after_01_alpha_approved.pdf` (4 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_02_beta_underreview.pdf` (3 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_03_alpha_phonemode.pdf` (4 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_04_blank_rubric.pdf` (3 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_05_alpha_mobile375.pdf` (4 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_06_teacher_observation_sheet.pdf` (3 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_07_gamma_returned.pdf` (3 pages)
  - `artifacts/print-debt-01-04-antigravity-remediation/after_08_delta_draft.pdf` (3 pages)
  - Visual PNG renders inspected under `artifacts/print-debt-01-04-antigravity-remediation/renders/`, plus `after_pdf_inspection.json`, `before_after_comparison.json`, `acceptance_matrix.csv`, and `test_results.json`.
- **Protected Databases**: `EduScopeDb`, `EduScopeDb_New`, and `EduScope_IT_20261130_074913_77806c05` verified `ONLINE` and untouched.
