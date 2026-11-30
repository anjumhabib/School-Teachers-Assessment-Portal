# EduScope — Phase 5 Scenario05 Save Draft Preserves Numeric Zero Test Failure Analysis

## 1. Executive Summary

During automated testing of Phase 5 in Visual Studio 2026 Test Explorer, `EduScope.UnitTests` reported 44 passed (100%), but `EduScope.IntegrationTests` reported 110 passed and 1 failed out of 111 tests. The failing test was:

```text
EduScope.IntegrationTests.Phase5AssignmentAndExecutionIntegrationTests.Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero
```

**Assertion Failure**:
```text
Assert.Equal() Failure: Values differ
Expected: OK
Actual:   BadRequest
```

The server returned `HTTP 400 Bad Request` instead of `HTTP 200 OK`.

This document records the complete root cause analysis, state isolation diagnosis, resolution implemented, and verification results across multiple consecutive test runs.

---

## 2. Root Cause Analysis

### 2.1 The Symptom
In `Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero`, the test executed:
1. `GET /api/v1/tasks/my` as Coordinator Sana Fatima.
2. Selected the first task matching: `var task = tasks.First(t => t.Status == "InProgress" || t.Status == "Scheduled");`.
3. Requested `GET /api/v1/tasks/{task.Id}/details`.
4. Extracted `var primaryInst = det.AssessmentInstances.First();`.
5. Called `POST /api/v1/assessments/{primaryInst.Id}/draft` with `NumericScore = 0.0m` and `StringValue = "0"`.

The API returned `HTTP 400 Bad Request` with the response body:
```json
{
  "success": false,
  "data": null,
  "message": "Assessment is in 'Submitted' status and cannot be edited as draft.",
  "errors": null,
  "correlationId": null
}
```

### 2.2 Why `primaryInst` was in `Submitted` Status
In `EduScope.Infrastructure.Services.AssessmentExecutionService.SaveDraftAssessmentAsync`, the method enforces domain immutability:
```csharp
if (inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.Approved)
    throw new InvalidOperationException($"Assessment is in '{inst.Status}' status and cannot be edited as draft.");
```
This invariant check is strictly correct: an assessment under review or approved must never be modified by draft autosave.

The test failed because `det.AssessmentInstances.First()` resolved to instance `220846EE-C5B3-40C3-8412-540283F3EBC0` on task `95C8822E-8611-45A2-B0DA-2AD618228D58`.
Querying the database revealed that instance `220846EE...` had been transitioned to `Status = 2 (Submitted)` by `Scenario06_AssessmentExecution_Submit_ComputesAuthoritativeScore_AndLocksDraft`.

### 2.3 Cross-Scenario Test Fixture Contamination
On a persistent SQL Server test database (`EduScopeDb`):
1. `Scenario06` and `Scenario05` both queried `GET /api/v1/tasks/my`.
2. Both filtered tasks by `t.Status == "InProgress" || t.Status == "Scheduled"`. Because `GetTasksAsync` orders occurrences deterministically by `IdempotencyKey`, both scenarios selected the exact same task (`95C8822E...`).
3. Both scenarios then took `det.AssessmentInstances.First()`, selecting instance `220846EE...`.
4. When `Scenario06` ran, it called `POST /api/v1/assessments/{primaryInst.Id}/submit`, successfully setting `inst.Status = AssessmentStatus.Submitted`.
5. When `Scenario05` subsequently ran (or when tests ran again in Visual Studio Test Explorer), it attempted to save a draft on that submitted instance, triggering the `InvalidOperationException` and returning HTTP 400.
6. Furthermore, if `Scenario06` was re-run, it would attempt to submit the same instance again, triggering `InvalidOperationException: Assessment has already been Submitted.`

In addition, in `AssessmentExecutionService.GetTaskDetailsAsync` and `TasksController.cs`:
`instances.FirstOrDefault()` blindly selected the first instance without checking whether it was in `Draft` or `Returned` status. If an occurrence had both a Submitted and a Draft instance, the criteria tree was bound to the Submitted instance instead of the active draft.

---

## 3. Implemented Corrections

### 3.1 Test Fixture Dynamic Resolution & Isolation Helper
In `tests/EduScope.IntegrationTests/Phase5AssignmentAndExecutionIntegrationTests.cs`, introduced a dedicated isolation helper:
```csharp
private async Task<(TaskDto Task, TaskDetailDto Detail, AssessmentInstanceDto Instance)> GetEditableAssessmentAsync(
    string coordinatorToken,
    string scenarioName)
```
**Mechanism**:
1. Queries the coordinator's existing tasks via `GET /api/v1/tasks/my`.
2. Iterates over occurrences and retrieves task details via `GET /api/v1/tasks/{id}/details`.
3. Selects an assessment instance specifically in `Draft` or `Returned` status:
   ```csharp
   var editable = d?.AssessmentInstances?.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned");
   ```
4. If all pre-existing tasks in the database have already been submitted or completed, it uses Principal Nadia's credentials to dynamically provision a dedicated assignment plan with `GenerateImmediateOccurrence = true` for Sana Fatima.
5. Queries `GET /api/v1/tasks/my` and retrieves the newly generated draft instance.
6. Returns `(task, detail, editable)` guaranteeing an editable instance in `Draft` status for the scenario.

### 3.2 Refactoring `Scenario05` and `Scenario06`
- **`Scenario05_AssessmentExecution_SaveDraft_PreservesNumericZero`**:
  - Uses `GetEditableAssessmentAsync(token, "Scenario05")`.
  - Saves draft with `NumericScore = 0.0m` and `StringValue = "0"`.
  - Asserts `saveResp.StatusCode == HttpStatusCode.OK`.
  - Reloads instance via `GET /api/v1/assessments/{primaryInst.Id}`.
  - Formally asserts `savedResp != null`, `savedResp.NumericScore != null`, and `savedResp.NumericScore.Value == 0.0m`.
- **`Scenario06_AssessmentExecution_Submit_ComputesAuthoritativeScore_AndLocksDraft`**:
  - Uses `GetEditableAssessmentAsync(token, "Scenario06")`.
  - Submits valid responses, asserts `HttpStatusCode.OK`.
  - Asserts `Status == "Submitted"` and `NormalizedPercentage > 0`.
  - Confirms draft modification is rejected post-submission.

### 3.3 Active Draft Preference in Service & MVC Controller
- In `src/EduScope.Infrastructure/Services/AssessmentExecutionService.cs` (`GetTaskDetailsAsync`):
  ```csharp
  // Build Criteria Tree with existing responses from the primary active instance (preferring active draft or returned instance)
  var primaryInstance = instances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft || i.Status == AssessmentStatus.Returned)
      ?? instances.FirstOrDefault();
  ```
- In `src/EduScope.Web/Controllers/TasksController.cs` (`SaveDraft` and `SubmitAssessment`):
  ```csharp
  var primary = taskDetail?.AssessmentInstances.FirstOrDefault(i => i.Status == "Draft" || i.Status == "Returned")
      ?? taskDetail?.AssessmentInstances.FirstOrDefault();
  ```

---

## 4. Verification Evidence

### 4.1 Solution Build
- `dotnet build EduScope.slnx --configuration Debug`: **0 Errors, 0 Warnings**.
- `dotnet build EduScope.slnx --configuration Release`: **0 Errors, 0 Warnings**.

### 4.2 Isolated Scenario Executions
- `Scenario05`: **Passed** (HTTP 200 OK, `NumericScore = 0.0m` verified).
- `Scenario06`: **Passed** (HTTP 200 OK, `Status = Submitted`, draft locked).
- Re-executing `Scenario05` immediately after `Scenario06`: **Passed** (demonstrating zero cross-test interference).

### 4.3 Full Solution Test Suite (Run 1)
```text
EduScope.UnitTests:        Passed: 44, Failed: 0, Skipped: 0
EduScope.IntegrationTests: Passed: 111, Failed: 0, Skipped: 0
Total:                     155 Passed, 0 Failed, 0 Skipped (100% Green)
```

### 4.4 Consecutive Idempotency Run (Run 2)
```text
EduScope.UnitTests:        Passed: 44, Failed: 0, Skipped: 0
EduScope.IntegrationTests: Passed: 111, Failed: 0, Skipped: 0
Total:                     155 Passed, 0 Failed, 0 Skipped (100% Green)
```

### 4.5 Direct SQL Server Persistence Check
Querying `AssessmentResponses` in `EduScopeDb`:
```sql
SELECT Id, AssessmentInstanceId, CriterionId, NumericScore, StringValue, IsNotApplicable
FROM AssessmentResponses
WHERE NumericScore = 0.00;
```
Result confirmed rows with `NumericScore = .00`, `StringValue = '0'`, and `IsNotApplicable = 0`, demonstrating that numeric zero is distinguished from `null`, unanswered, or N/A.
