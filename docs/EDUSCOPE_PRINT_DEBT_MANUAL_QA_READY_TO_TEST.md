# EduScope — Manual QA Guide: PRINT-DEBT-01 through PRINT-DEBT-04

This guide lets you run **MT-PRINT-01 through MT-PRINT-10** immediately using Visual Studio 2026 **F5** against the dedicated, isolated database **`EduScope_ManualQA_PrintDebt`** on `ANJUM-MAC`.

---

## 1. Visual Studio 2026 F5 Startup (2-Minute Setup)

1. Open `EduScope.slnx` in **Visual Studio 2026**.
2. Right-click the Solution → **Configure Startup Projects...** → select **Multiple startup projects**:
   - `EduScope.Api`: **Start**, Launch Profile = **`ManualQA-PrintDebt`**
   - `EduScope.Web`: **Start**, Launch Profile = **`ManualQA-PrintDebt`**
3. Press **F5**. The browser opens `https://localhost:7172` connected to `EduScope_ManualQA_PrintDebt`.
4. **Switching back afterward:** Change the Launch Profile on `EduScope.Api` and `EduScope.Web` back to **`https`**. Your default `appsettings.json` and historical databases (`EduScopeDb`, `EduScopeDb_New`) were never modified.

---

## 2. Test Accounts Index (No Passwords Stored in Git)

All QA accounts use the same local development demo password configured during seeding (shared separately / identical to the standard local dev seeded demo password). Sign in at `/auth/login`.

| Account Email | Role(s) | School & Branch | Used In |
| :--- | :--- | :--- | :--- |
| `nadia@greenfield.edu.pk` | Principal | School A · Main Campus | MT-PRINT-01, 02, 03, 06, 09 |
| `farah@greenfield.edu.pk` | Senior Coordinator | School A · Main Campus | MT-PRINT-02, 07 |
| `sana@greenfield.edu.pk` | Coordinator (Evaluator) | School A · Main Campus | MT-PRINT-07, 08 |
| `hina@greenfield.edu.pk` | Teacher | School A · Main Campus | MT-PRINT-04, 05, 09, 10 |
| `qa.teacher.srcoord@greenfield.edu.pk` | Teacher + Senior Coordinator | School A · Main Campus | MT-PRINT-02 |
| `qa.teacher.principal@greenfield.edu.pk` | Teacher + Principal | School A · Main Campus | MT-PRINT-03 |
| `qa.schoolb.supervisor@greenfield.edu.pk` | Principal | School B · School B Campus (QA) | MT-PRINT-06 |
| `qa.schoolb.conflict@greenfield.edu.pk` | Senior Coordinator (with conflicting School A branch grant) | School B · School B Campus (QA) | MT-PRINT-06 |

---

## 3. One-Page Test Data Index

| Test ID | Record Title | Starting Status | Direct URL |
| :--- | :--- | :--- | :--- |
| **MT-PRINT-01** | `MANUAL QA 01 - Principal Release` | Approved, Unreleased | `/observations` (Awaiting Release) |
| **MT-PRINT-02** | `MANUAL QA 02 - SeniorCoordinator Self Release` | Approved, Unreleased | `/observations/18040a35-909c-4ad5-95ef-d81dc28c078c` |
| **MT-PRINT-03** | `MANUAL QA 03 - Principal Self Release` | Approved, Unreleased | `/observations/ae1daac3-a0e0-4711-b5f1-946c3047819a` |
| **MT-PRINT-04** | `MANUAL QA 04 - Hidden Until Release` | Approved, Unreleased | `/observations/0a8dd847-bba1-4027-953e-f6ade4a87e57` |
| **MT-PRINT-05** | `MANUAL QA 05 - Released Teacher Feedback` | Approved, Released, Unacknowledged | `/observations/806bf914-a634-460b-8e0c-f90f88a2e755` |
| **MT-PRINT-06A** | `MANUAL QA 06A - School A Private Observation` | Approved, Unreleased | `/observations/2cb4a768-86a7-4ff7-8af6-029ef7c7456a` |
| **MT-PRINT-06B** | `MANUAL QA 06B - School B Observation` | Submitted | `/tasks/a41b179d-5849-4755-b22d-9aa9e5bb6b56` |
| **MT-PRINT-07/08** | `MANUAL QA 07 - Student Batch Print` | Mixed (Alpha Approved 88%, Beta UnderReview 0, Gamma Returned N/A, Delta Draft) | `/tasks/11592855-0c55-4b89-a792-09772d31bf37` |
| **MT-PRINT-09** | `MANUAL QA 09 - Teacher Observation Print` | Approved, Released | `/observations/274a872b-eb4a-4bac-8317-94d8652a9ffe` |
| **MT-PRINT-10** | `MANUAL QA 10 - Long Observation Print` | Approved, Released | `/observations/e3ec92b0-99e3-4d1a-9b57-b6e90a3d14e2` |

---

## 4. Step-by-Step Test Instructions (`MT-PRINT-01` – `MT-PRINT-10`)

### MT-PRINT-01 — Authorized Principal Release
- **Log in as:** `nadia@greenfield.edu.pk` (School A)
- **Menu:** **Observations** → **Awaiting Release** (`/observations`)
- **Record:** `MANUAL QA 01 - Principal Release` (Starting: `Approved`, `Awaiting Release`)
- **Steps:** Click **Release to Teacher** → confirm in modal.
- **PASS:** Status changes to `Released`; Teacher Hina can now see it.
- **Mutates record?** Yes (one-time release; repeatable only after DB reset).

### MT-PRINT-02 — Dual-Role Teacher + SeniorCoordinator Self-Release Blocked
- **Log in as:** `qa.teacher.srcoord@greenfield.edu.pk` (School A)
- **Menu:** **Observations** (`/observations`) and direct URL `/observations/18040a35-909c-4ad5-95ef-d81dc28c078c`
- **Record:** `MANUAL QA 02 - SeniorCoordinator Self Release` (Starting: `Approved`, `Unreleased`)
- **PASS:** Record is NOT listed in Awaiting Release or My Observations; direct URL returns Not Found (404). Log in as `nadia@greenfield.edu.pk` to confirm Principal Nadia CAN see and release it.
- **Mutates record?** No (if you stop before releasing as Nadia).

### MT-PRINT-03 — Dual-Role Teacher + Principal Self-Release Blocked
- **Log in as:** `qa.teacher.principal@greenfield.edu.pk` (School A)
- **URL:** `/observations/ae1daac3-a0e0-4711-b5f1-946c3047819a`
- **Record:** `MANUAL QA 03 - Principal Self Release` (Starting: `Approved`, `Unreleased`)
- **PASS:** Denied (404) and absent from Awaiting Release. Log in as `farah@greenfield.edu.pk` (or `nadia@greenfield.edu.pk`) to confirm a separate authorized supervisor CAN see it.
- **Mutates record?** No.

### MT-PRINT-04 — Unreleased Observation Hidden From Target Teacher
- **Log in as:** `hina@greenfield.edu.pk` (School A)
- **Menu:** **My Observations** (`/observations`) and direct URL `/observations/0a8dd847-bba1-4027-953e-f6ade4a87e57`
- **Record:** `MANUAL QA 04 - Hidden Until Release` (Starting: `Approved`, `Unreleased`)
- **PASS:** Absent from My Observations; direct URL shows Not Found (404).
- **Mutates record?** No (repeatable).

### MT-PRINT-05 — Released Teacher Feedback, Reflection & Privacy
- **Log in as:** `hina@greenfield.edu.pk` (School A)
- **Menu:** **My Observations** → click **View Feedback** on `MANUAL QA 05 - Released Teacher Feedback` (`/observations/806bf914-a634-460b-8e0c-f90f88a2e755`)
- **Steps:** Verify `QA_PUBLIC_FINAL_FEEDBACK_MT05` is visible and `QA_INTERNAL_RETURN_MARKER_MT05` / `QA_INTERNAL_TIER1_MARKER_MT05` are **absent**. Check **I confirm that I have read this observation and its feedback**, enter text in **My Reflection (Optional)**, and click **Acknowledge Observation**.
- **PASS:** Acknowledgement saves cleanly and persists on refresh; no internal Tier 1 or return markers appear.
- **Mutates record?** Yes (acknowledgement is one-time).

### MT-PRINT-06 — Cross-School & Conflicting Branch-Grant Isolation
- **Log in as:** `qa.schoolb.supervisor@greenfield.edu.pk` and then `qa.schoolb.conflict@greenfield.edu.pk` (School B)
- **Menu:** **Observations**, **Tasks**, **Reviews**
- **PASS:** Neither School B account sees `MANUAL QA 06A - School A Private Observation` (`/observations/2cb4a768-86a7-4ff7-8af6-029ef7c7456a` returns 404). `qa.schoolb.supervisor@greenfield.edu.pk` sees `MANUAL QA 06B - School B Observation`.
- **Mutates record?** No (repeatable).

### MT-PRINT-07 — Student Batch Print Identity, Status & Scores
- **Log in as:** `sana@greenfield.edu.pk` (School A)
- **Menu:** **My Tasks** → open `MANUAL QA 07 - Student Batch Print` (`/tasks/11592855-0c55-4b89-a792-09772d31bf37`)
- **Steps:** Switch between **QA Student Alpha** (`Approved`, `88% (44 / 50 pts)`), **QA Student Beta** (`UnderReview`, numeric `0`), **QA Student Gamma** (`Returned`, N/A with reason), and **QA Student Delta** (`Draft`). Click **Print Current Assessment** for Alpha and Beta.
- **PASS:** Print preview shows the exact selected student's name, roll number (`QA-101`..`QA-104`), status, score, and answers with zero cross-student leakage or transient alerts.
- **Mutates record?** No (repeatable).

### MT-PRINT-08 — Blank Rubric Print Isolation
- **Log in as:** `sana@greenfield.edu.pk` (on `MANUAL QA 07 - Student Batch Print`)
- **Steps:** After viewing Alpha/Beta/Gamma, click **Print Blank Rubric**.
- **PASS:** Title reads **BLANK ASSESSMENT RUBRIC**, fits cleanly on 2 A4 pages, and contains **zero** student names, scores, answers, remarks, or approval history.
- **Mutates record?** No (repeatable).

### MT-PRINT-09 — Teacher vs Supervisor Observation Print Comparison
- **Log in as:** `hina@greenfield.edu.pk` → open `MANUAL QA 09 - Teacher Observation Print` (`/observations/274a872b-eb4a-4bac-8317-94d8652a9ffe`) → click **Print Observation Sheet**.
- **Then log in as:** `nadia@greenfield.edu.pk` → open `/tasks/11cf1b6d-79ba-4316-90a7-3d3e62261022` → click **Print Current Assessment**.
- **PASS:** Hina's print shows `QA_PUBLIC_FINAL_FEEDBACK_MT09` and **no** `QA_INTERNAL_RETURN_MARKER_MT09` or `QA_INTERNAL_TIER1_MARKER_MT09` or acknowledgement form controls. Nadia's print shows full Decision History including both internal markers.
- **Mutates record?** No (repeatable).

### MT-PRINT-10 — Long Multi-Page Observation Print Fidelity
- **Log in as:** `hina@greenfield.edu.pk` → open `MANUAL QA 10 - Long Observation Print` (`/observations/e3ec92b0-99e3-4d1a-9b57-b6e90a3d14e2`) → click **Print Observation Sheet** (Save as PDF).
- **PASS:** Multi-page A4 PDF contains all 12 paragraphs, all 10 criteria, and ends with `END_OF_MANUAL_QA_LONG_OBSERVATION` with no clipped text or stranded rubric heading.
- **Mutates record?** No (repeatable).

---

## 5. Resetting `EduScope_ManualQA_PrintDebt` (Only)

If you want to reset the manual QA database back to its clean starting state, drop **only** `EduScope_ManualQA_PrintDebt` in SQL Server Management Studio and re-run the seed script. Never touch `EduScopeDb`, `EduScopeDb_New`, or `EduScope_IT_20261130_074913_77806c05`.
