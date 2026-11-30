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

## 2. Standard Report Types

| Report Name | Scope | Key Metrics Included | Formats |
| :--- | :--- | :--- | :--- |
| **Weekly Coordinator Summary** | Coordinator / Campus | Assessments completed vs. scheduled, pending reviews, overdue items. | DOCX, PDF, CSV |
| **Teacher Performance Appraisal** | School / Teacher | Average scores across criteria (Lesson planning, engagement, questioning, management), historical trends. | DOCX, PDF |
| **Student Notebook Inspection Report** | Section / Subject | Work completion percentage, handwriting neatness score, teacher checking compliance. | DOCX, PDF, CSV |
| **Syllabus Coverage Tracking** | Branch / Grade / Subject | Planned vs. completed curriculum units, pacing delay alerts. | PDF, CSV |
| **Corrective Action Status Report** | School / Department | Open vs. resolved improvement actions, high-severity overdue items. | PDF, CSV |
| **Multi-School Benchmarking Report** | Organization (Owner) | Cross-school comparison of average scores, completion rates, inspection compliance. | DOCX, PDF, CSV |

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
