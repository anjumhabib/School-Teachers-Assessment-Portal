# EduScope — Assessment & Scoring Engine Specification

## 1. Rubric Tree Model & Criteria Hierarchy

Assessment templates in EduScope are modeled as hierarchical directed acyclic graphs (trees) of criteria using parent pointers (`ParentId`). This enables unlimited nested depth while preventing cycles and orphan nodes.

```
Classroom Observation Template (Root)
 ├── C1: Lesson plan available (ResponseType: YesNo, ScoringMode: Direct, Weight: 1, Max: 1)
 ├── C2: Teaching Methodology (ResponseType: Group/None, ScoringMode: Derived, Weight: 2)
 │    ├── C3: Student Engagement (ResponseType: Rating1To5, ScoringMode: Direct, Weight: 1, Max: 5)
 │    └── C4: Questioning Techniques (ResponseType: Group/None, ScoringMode: Derived, Weight: 1)
 │         ├── C5: Open-ended questions used (ResponseType: YesNo, ScoringMode: Direct, Weight: 1, Max: 1)
 │         └── C6: Quality of questions (ResponseType: Rating1To5, ScoringMode: Direct, Weight: 1, Max: 5)
 ├── C7: Classroom Management (ResponseType: Rating1To5, ScoringMode: Direct, Weight: 2, Max: 5)
 └── C8: Recommendations (ResponseType: RemarksOnly, ScoringMode: None, Weight: 0)
```

### Invariants & Validation (`TemplateHierarchyValidator`):
1. **Cycle Detection**:
   - `ValidateCanSetParent(allCriteria, criterionId, newParentId, out error)`:
     - Criterion cannot be its own parent (`criterionId == newParentId`).
     - New parent cannot be a descendant of the criterion being moved. Descendant traversal uses depth-first collection across the existing tree.
   - `ValidateNoCycles(criteria, out error)`:
     - Iterates through all criteria, traversing parent links with a `HashSet<Guid>` visited tracker. Detects self-cycles, direct cycles ($A \to B \to A$), and indirect cycles ($A \to B \to C \to A$).
2. **Tree Integrity**:
   - `ValidateTreeIntegrity(criteria, out errors)`:
     - Version must contain at least one criterion before publishing.
     - Detects dangling `ParentId` references that point to non-existent criterion IDs.
     - Ensures weights and maximum scores are non-negative for all scored criteria.
3. **Immutability & Version Lifecycle**:
   - Once published, a `TemplateVersion` is frozen and permanently immutable.
   - Any attempt to add, update, delete, or reorder criteria in a published version throws `InvalidOperationException` (HTTP 400).
   - Updates must be made by creating a new `TemplateVersion` (`Draft`), which deep-clones all criteria and preserves the existing hierarchy with newly allocated GUIDs.

---

## 2. Response Types & Input Models

| Response Type | Value Type | Description & Behavior |
| :--- | :--- | :--- |
| **`Rating1To5`** | Numeric (1–5) | 1 to 5 star rating. Normalized as $(\text{Score} / 5) \times 100\%$. |
| **`YesNo`** | Boolean / String | Yes (100% / MaxScore), No (0% / MinScore). |
| **`NumericMarks`** | Decimal | Arbitrary numeric score between `MinScore` and `MaxScore`. |
| **`Percentage`** | Decimal (0–100) | Direct percentage input (0.00% to 100.00%). |
| **`Choice`** | String | Configurable dropdown options defined via `ChoiceOptionsJson`. |
| **`ShortText`** | String | Single-line text input for short answers. |
| **`LongText`** | String | Multi-line textarea for detailed qualitative notes. |
| **`Date`** | Date (YYYY-MM-DD) | Date picker input for timeline declarations. |
| **`EvidenceUpload`**| File Reference | Secure file attachment link via `FileAttachment` entity. |
| **`RemarksOnly`** | String | Qualitative feedback or coordinator remarks without scoring impact. |
| **`Informational`** | None | Header or instructional text; excluded from scoring and input. |

---

## 3. Scoring Modes & Mathematical Formulas

The `AssessmentScoreCalculator` evaluates criterion scores and aggregates overall percentages using deterministic formulas:

### A. Direct Scoring Mode
The evaluator inputs a score directly on this criterion.
- Normalized score:
  $$S_i = \frac{\text{Earned}_i - \text{Min}_i}{\text{Max}_i - \text{Min}_i} \times 100\%$$
- Effective contribution:
  $$\text{Weighted Contribution}_i = S_i \times W_i$$

### B. Derived Scoring Mode
The criterion is evaluated purely from its children.
- Evaluates each applicable child criterion:
  $$S_{\text{derived}} = \frac{\sum_{\text{applicable children}} (S_j \times W_j)}{\sum_{\text{applicable children}} W_j}$$
- If no children are applicable (or all children are marked N/A), $S_{\text{derived}} = \text{null}$.

### C. Hybrid Scoring Mode
The criterion has BOTH a direct parent score and child criteria scores. To prevent double-counting child points into the parent:
$$\text{Score}_{\text{hybrid}} = \frac{W_{\text{direct}} \cdot S_{\text{direct}} + \sum (W_j \cdot S_j)}{W_{\text{direct}} + \sum W_j}$$
Where:
- $W_{\text{direct}}$ is the parent criterion's own weight.
- $S_{\text{direct}}$ is the normalized direct parent score (0–100%).
- $W_j$ is the weight of child $j$.
- $S_j$ is the normalized score of child $j$ (0–100%).

### D. None / Group Scoring Mode
Container header that groups related sub-criteria without carrying its own score. Points and weights propagate strictly from child criteria.

---

## 4. Score Normalization & N/A Handling Policy

1. **Not Applicable (`N/A`) Exclusion**:
   - Criteria where `AllowNotApplicable = true` can be marked as N/A by the evaluator with a mandatory explanation.
   - Criteria marked N/A are **completely excluded from both the numerator and denominator**:
     $$\text{Overall Percentage} = \frac{\sum_{\text{applicable}} (\text{Normalized Score}_k \times W_k)}{\sum_{\text{applicable}} W_k}$$
   - The remaining applicable criteria automatically re-absorb the total percentage share proportionally to their relative weights.
2. **Zero Applicable Criteria (All N/A)**:
   - If all criteria under a node or across an entire template evaluation are marked N/A, the overall score evaluates to **`null` (unscored)** rather than `0.00%`.
3. **Rounding & Clamping**:
   - All scores are clamped between 0.00% and 100.00%.
   - Intermediate and final percentage scores are rounded to two decimal places using `MidpointRounding.AwayFromZero`.

---

## 5. Worked Example: Classroom Observation Template

Consider the following assessment structure:

| Code | Title | Response Type | Mode | Max | Weight | Evaluator Input | Normalized Score ($S_i$) | Weighted Contribution |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **C1** | Lesson Plan Alignment | YesNo | Direct | 1 | 20 | "Yes" | 100.00% | $100 \times 20 = 2000$ |
| **C2** | Pedagogical Delivery | NoneGroup | Derived | — | 50 | *Aggregated* | 82.50% | $82.50 \times 50 = 4125$ |
| ├── **C2.1** | Student Engagement | Rating1To5 | Direct | 5 | 30 | 4 ★ | 80.00% | ($80 \times 30 = 2400$) |
| └── **C2.2** | Concept Clarity | Rating1To5 | Direct | 5 | 20 | 4.3 ★ (86%) | 86.00% | ($86 \times 20 = 1720$) |
| **C3** | Lab Safety Compliance | Rating1To5 | Direct | 5 | 30 | N/A | **Excluded** | **Excluded** |

### Step 1: Compute C2 (Derived Group)
- Children weights: $30 + 20 = 50$.
- Child weighted sum: $2400 + 1720 = 4120$.
- $S_{\text{C2}} = 4120 / 50 = 82.40\%$.

### Step 2: Handle C3 (Marked N/A)
- C3 is excluded.
- Total applicable weight: $20 \ (\text{C1}) + 50 \ (\text{C2}) = 70$. (C3's 30 weight dropped from denominator).

### Step 3: Compute Overall Template Percentage
- Total earned points: $(100\% \times 20) + (82.40\% \times 50) = 2000 + 4120 = 6120$.
- Evaluated weight denominator: $20 + 50 = 70$.
- Overall Percentage: $6120 / 70 = \mathbf{87.43\%}$.

---

## 6. Teacher Forms Separation of Concerns

Teacher self-declarations and progress monitoring forms (`TeacherForm`, `TeacherFormResponse`) are decoupled from independent coordinator evaluations:
1. **Teacher Progress Declarations**:
   - Syllabus pacing (e.g. "On Schedule", "Minor Delay").
   - Daily lesson plan completion and topics covered.
   - Self-review and reflection on curriculum delivery.
   - Evidence file attachment (lesson notes, work sheets).
2. **Coordinator Evaluations**:
   - Independent observations and scoring rubric ratings.
   - Evaluated without teacher editing access.
   - Teachers view evaluations only after formal supervisor release.

---

## 7. Interactive Score Preview & Serialization Mechanics

The template preview UI (`/templates/{id}/preview`) enables real-time mathematical validation of rubric criteria and weights prior to publishing:

1. **Client-Side Value Serialization**:
   - **`YesNo`**: Serialized as numeric `1` for Yes, numeric `0` for No, and `null` if unselected. String representation carries `"Yes"` or `"No"`.
   - **`Rating1To5`**: Serialized as numeric integer `1` through `5` matching the checked star button.
   - **`NumericMarks` & `Percentage`**: Parsed as floating-point decimals clamped to criterion bounds.
   - **`Not Applicable (N/A)`**: Checked checkbox sets `isNotApplicable = true`, carrying a mandatory `notApplicableReason`. Criteria marked N/A exclude their weight from scoring.
2. **Request Event Architecture & Deduplication**:
   - The preview form binds a single delegated listener on `#preview-form`.
   - Discrete user interactions (radio buttons, checkboxes, dropdown selects) dispatch `change` events triggering immediate calculation.
   - Continuous text/number typing dispatches `input` events debounced by 250 milliseconds.
   - This eliminates duplicate requests per user click.
3. **Concurrency & Race Condition Protection**:
   - Each recalculation request increments a monotonic sequence counter (`currentCalculationId`).
   - Any in-flight HTTP request is cancelled via `AbortController.abort()`.
   - Incoming responses matching an older sequence ID are silently discarded, guaranteeing the UI always reflects the user's latest interaction state.

---

## 8. Runtime Assessment Execution & Submission Workflow (Phase 5)

Assessment execution occurs on `/tasks/{id}` via `IAssessmentExecutionService`:

1. **Template Version Freezing**:
   - The task occurrence is irrevocably pinned to a specific immutable `TemplateVersionId` upon generation.
   - Even if subsequent template versions are published, existing in-flight assessments execute against their original version snapshot.
2. **Draft Autosave & Numeric 0 Invariant**:
   - Autosaving draft evaluations occurs via `PUT /api/v1/assessments/{id}/draft` (also mapped to `POST`).
   - Responses with numeric score `0` (such as "No" selections or 0 marks) are strictly preserved as valid values, never discarded as falsy or unset.
   - EF Core entity state is explicitly marked as `EntityState.Added` for new response rows to eliminate `DbUpdateConcurrencyException`.
   - In-memory collection responses are grouped using `.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last())` to safely absorb any duplicate criteria responses without throwing `ArgumentException`.
3. **Authoritative Server-Side Scoring & Submission**:
   - The coordinator submits the assessment via `POST /api/v1/assessments/{id}/submit`.
   - The server verifies:
     - All mandatory criteria (`IsRequired = true`) have non-null responses or valid N/A explanations.
     - The coordinator is authorized to evaluate this target.
     - The assessment is in `InProgress`, `Scheduled`, or `Returned` status.
   - The server calculates authoritative scores using `AssessmentScoreCalculator`:
     $$\text{RawTotalScore} = \sum_{\text{applicable}} S_i \times W_i$$
     $$\text{MaxPossibleScore} = \sum_{\text{applicable}} W_i$$
     $$\text{NormalizedPercentage} = \frac{\text{RawTotalScore}}{\text{MaxPossibleScore}}$$
   - Consumes monthly SaaS quota (`MaxAssessmentsPerMonth`) via `IFeatureEntitlementService`.
   - Updates status to `Submitted` and sets `SubmittedAtUtc`.
   - Locks the form to read-only state for the coordinator, pending supervisory review.
