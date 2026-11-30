# EduScope — Workflow, Recurrence & Approval Specification

## 1. Task Recurrence Engine

The Task Recurrence Engine (`TaskRecurrenceService`) automates the generation of task occurrences from recurring `AssignmentPlan` blueprints.

### Scheduling Frequencies:
- **`OneTime`**: Generates a single occurrence on the specified target date.
- **`Daily`**: Generates occurrences on school working days (skipping weekends and declared holidays).
- **`Weekly`**: Generates occurrences on specified weekdays (e.g., every Monday).
- **`Monthly`**: Generates occurrences on a fixed day of each month or relative week (e.g., 1st Tuesday).
- **`Quarterly` / `Term`**: Generates occurrences aligned with academic term checkpoints.

### Idempotency & Conflict Prevention
1. **Idempotency Key**: Every generated occurrence carries a deterministic unique key:
   $$\text{IdempotencyKey} = \text{AssignmentId} + \text{"\_"} + \text{TargetType} + \text{"\_"} + \text{TargetId} + \text{"\_"} + \text{ScheduledDate.ToString("yyyyMMdd")}$$
2. **Unique Index**: Database enforces `UNIQUE(IdempotencyKey)`.
3. If background scheduler triggers multiple times or worker restarts, duplicate occurrences are impossible.

---

## 2. Assessment State Machine

```mermaid
stateDiagram-v2
    [*] --> Scheduled : Recurrence Worker or Manual Assignment
    Scheduled --> InProgress : Coordinator Opens / Saves Draft
    InProgress --> Submitted : Coordinator Submits Completed Assessment
    Submitted --> UnderReview : Approver Opens Submission
    UnderReview --> Approved : Approver Approves
    UnderReview --> Returned : Approver Returns with Feedback
    Returned --> InProgress : Coordinator Revises Assessment
    Approved --> Released : Visibility Policy Triggers Teacher Access
    Approved --> [*]
```

### State Rules:
- **`Scheduled`**: Future or pending task. Can be reassigned.
- **`InProgress`**: Draft responses saved. Coordinator can edit responses.
- **`Submitted`**: Locked for coordinator edits. In review queue.
- **`Returned`**: Returned by reviewer with mandatory explanation notes. Coordinator can modify responses and resubmit.
- **`Approved`**: Locked permanently. Immutable historical record.
---

## 3. Occurrence Generation Engine & Batch Expansion

The recurrence worker and manual triggers (`/api/v1/assessment-schedules/generate-due` and `/api/v1/assessment-assignments/{id}/generate-due`) execute the occurrence generation workflow:

1. **Active Plan Selection**:
   - Queries `AssignmentPlans` where `IsActive == true` and `Status == "Active"` and `StartDate <= cutoffDate` and `(EndDate == null || EndDate >= today)`.
2. **Occurrence Advancement Loop**:
   - Computes target occurrence date starting from `NextOccurrenceDate ?? StartDate`.
   - While `occurrenceDate <= cutoffDate`:
     - Identifies target entities according to `TargetType`:
       - **`Teacher`**: Creates single occurrence for `TargetTeacherUserId`.
       - **`Student` (Batch)**: If `ExecutionMode == "Batch"` and `ClassSectionId` is specified, resolves all active enrolled students via `IStudentEnrollmentService` and expands `AssessmentInstance` records per student under a single parent `TaskOccurrence`.
       - **`Class` / `Subject`**: Expands target occurrences per section or offering.
     - Formulates deterministic `IdempotencyKey`:
       $$\text{IdempotencyKey} = \{\text{PlanId}\}\_\{\text{TargetType}\}\_\{\text{TargetId}\}\_\{\text{Date:yyyyMMdd}\}$$
     - Checks existence in database; if not found, persists new `TaskOccurrence` and associated `AssessmentInstance` initialized with current published template version (`TemplateVersionId`).
     - Computes `DueDate = occurrenceDate.AddDays(DueDaysOffset)` using working day logic.
     - Advances `occurrenceDate` using `TaskRecurrenceService.GetNextOccurrenceDate(frequency, recurrenceRule, occurrenceDate)`.
   - Updates `plan.LastOccurrenceDate` and `plan.NextOccurrenceDate` atomically.

---

## 4. Supervisory Review & Quality Gate

The supervisory review subsystem (`IAssessmentReviewService`, `/reviews`, `/api/v1/assessment-reviews`) enforces institutional quality checks:

1. **Role Authority**:
   - Restricted to `Principal`, `SeniorCoordinator`, `HOD`, and `SchoolAdmin`.
2. **No Self-Approval Invariant**:
   - Evaluator cannot approve their own assessment:
     $$\text{EvaluatorUserId} \neq \text{CurrentUserId}$$
   - Prevents conflicts of interest and guarantees independent supervisory sign-off.
3. **Approval Lifecycle**:
   - **Approve**: Transition `Status` from `Submitted` / `UnderReview` to `Approved`. Records `ApprovedAtUtc` and supervisor remarks. Permanently freezes evaluation.
   - **Return**: Transition `Status` from `Submitted` / `UnderReview` to `Returned`. Rejection reason is mandatory. Unlocks evaluation back to `InProgress` for coordinator remediation. Resubmission repeats the review cycle.
