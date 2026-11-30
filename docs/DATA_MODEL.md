# EduScope — Data Model Specification & Entity Relationship Design

## 1. Entity Groups Overview

The EduScope data model is partitioned into distinct logical entity groups:

1. **SaaS & Platform Entities**: `Tenant`, `School`, `Branch`, `Package`, `PackageVersion`, `PackageLimit`, `PackageFeature`, `OrganizationSubscription`, `SubscriptionPeriod`, `EntitlementOverride`, `UsageCounter`.
2. **Security & Identity**: `ApplicationUser`, `ApplicationRole`, `UserRoleMembership`, `UserScopeGrant`, `AuditLog`.
3. **Academic Master Data**: `AcademicSession`, `AcademicTerm`, `Grade`, `ClassRoom`, `Section`, `Subject`, `ClassSubjectOffering`, `TeacherSubjectMapping`, `CoordinatorScopeMapping`.
4. **Student Records**: `Student`, `StudentEnrollment`, `SectionTransferHistory`.
5. **Assessment Templates & Criteria**: `AssessmentTemplate`, `TemplateVersion`, `TemplateCriterion`, `RubricRatingOption`.
6. **Task Scheduling & Recurrence**: `AssignmentPlan`, `TaskOccurrence`, `TaskTargetItem`.
7. **Assessment Execution & Results**: `AssessmentInstance`, `AssessmentResponse`, `AssessmentScoreSummary`.
8. **Feedback & Quality Follow-ups**: `TeacherForm`, `ObservationRelease`, `CorrectiveAction`, `ActionFollowUp`.
9. **System Operations**: `Notification`, `FileAttachment`, `SystemSetting`.

---

## 2. Key Entity Definitions & Relationships

### 2.1 Tenancy & SaaS

```mermaid
erDiagram
    Tenant ||--o{ School : owns
    School ||--o{ Branch : contains
    Tenant ||--o{ OrganizationSubscription : subscribes
    Package ||--o{ PackageVersion : versions
    PackageVersion ||--o{ PackageLimit : specifies
    PackageVersion ||--o{ PackageFeature : enables
    PackageVersion ||--o{ OrganizationSubscription : binds
```

- **`Tenant`**:
  - `Id` (Guid, PK)
  - `Name` (nvarchar(200))
  - `Code` (nvarchar(50), Unique)
  - `Status` (TenantStatus: Active, Trial, Suspended, Archived)
  - `CreatedAtUtc`, `UpdatedAtUtc`
- **`School`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK -> Tenant.Id)
  - `Name` (nvarchar(200))
  - `Code` (nvarchar(50))
  - `LogoUrl` (nvarchar(500), nullable)
  - `IsActive` (bit)
- **`Branch`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK -> Tenant.Id)
  - `SchoolId` (Guid, FK -> School.Id)
  - `Name` (nvarchar(200))
  - `Code` (nvarchar(50))
  - `Address`, `City`, `Phone`, `Email`
  - `TimeZoneId` (nvarchar(100), default 'UTC')
  - `IsActive` (bit)

### 2.2 Assessment Template Tree

```mermaid
erDiagram
    AssessmentTemplate ||--o{ TemplateVersion : maintains
    TemplateVersion ||--o{ TemplateCriterion : contains
    TemplateCriterion ||--o{ TemplateCriterion : "parent/child"
    TemplateCriterion ||--o{ RubricRatingOption : defines
```

- **`AssessmentTemplate`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK)
  - `SchoolId` (Guid, nullable, FK)
  - `BranchId` (Guid, nullable, FK)
  - `Code` (nvarchar(50))
  - `Name` (nvarchar(200))
  - `Description` (nvarchar(max), nullable)
  - `Category` (nvarchar(100))
  - `TargetType` (AssessmentTargetType: Teacher, Student, Class, ClassSubject, Activity)
  - `TemplateType` (TemplateType: Assessment = 1, TeacherForm = 2)
  - `IsActive` (bit)
  - `CurrentPublishedVersionId` (Guid, nullable)
- **`TemplateVersion`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK)
  - `TemplateId` (Guid, FK -> AssessmentTemplate.Id)
  - `VersionNumber` (int)
  - `Status` (TemplateStatus: Draft, Published, Archived)
  - `ChangeSummary` (nvarchar(500), nullable)
  - `PublishedAtUtc` (datetime2, nullable)
  - `PublishedByUserId` (Guid, nullable)
  - `RowVersion` (rowversion concurrency token)
- **`TemplateCriterion`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK)
  - `TemplateVersionId` (Guid, FK -> TemplateVersion.Id)
  - `ParentId` (Guid, nullable, FK -> TemplateCriterion.Id)
  - `Code` (nvarchar(50))
  - `Title` (nvarchar(300))
  - `Description` (nvarchar(max), nullable)
  - `ResponseType` (CriterionResponseType: Rating1To5, YesNo, Percentage, NumericMarks, Choice, RemarksOnly, EvidenceUpload, MultipleChoice, ShortText, LongText, Date, Informational)
  - `ScoringMode` (CriterionScoringMode: NoneGroup, Direct, Derived, Hybrid)
  - `MinScore` (decimal(9,2))
  - `MaxScore` (decimal(9,2))
  - `Weight` (decimal(9,2))
  - `IsRequired` (bit)
  - `AllowNotApplicable` (bit)
  - `AllowRemarks` (bit)
  - `RequireRemarks` (bit)
  - `AllowEvidence` (bit)
  - `RequireEvidence` (bit)
  - `ChoiceOptionsJson` (nvarchar(max), nullable)
  - `ValidationRulesJson` (nvarchar(max), nullable)
  - `DisplayOrder` (int)

### 2.2.1 Teacher Forms & Progress Declarations

```mermaid
erDiagram
    AssessmentTemplate ||--o{ TeacherForm : instantiates
    TeacherForm ||--o{ TeacherFormResponse : contains
    TeacherFormResponse ||--o| FileAttachment : references
```

- **`TeacherForm`**:
  - `Id` (Guid, PK)
  - `TenantId`, `SchoolId`, `BranchId` (Guid, FK)
  - `TemplateId` (Guid, nullable, FK -> AssessmentTemplate.Id)
  - `TemplateVersionId` (Guid, nullable, FK -> TemplateVersion.Id)
  - `TeacherUserId` (Guid, FK -> ApplicationUser.Id)
  - `TeacherName` (nvarchar(200))
  - `AcademicSessionId`, `ClassSectionId`, `SubjectId` (Guid, nullable, FK)
  - `GradeName`, `SectionName`, `SubjectName` (nvarchar(100), nullable)
  - `Title` (nvarchar(250))
  - `ReportingPeriod` (nvarchar(100), nullable)
  - `FormDate` (datetime2)
  - `DueDate` (datetime2, nullable)
  - `CoveragePercentage` (decimal(5,2), nullable)
  - `Remarks` (nvarchar(max))
  - `Status` (nvarchar(50): Draft, Submitted, UnderReview, Reviewed)
  - `SubmittedAtUtc` (datetime2, nullable)
  - `ReviewedAtUtc` (datetime2, nullable)
  - `ReviewedByUserId` (Guid, nullable)
  - `RowVersion` (rowversion concurrency token)
- **`TeacherFormResponse`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK)
  - `TeacherFormId` (Guid, FK -> TeacherForm.Id)
  - `CriterionId` (Guid, FK -> TemplateCriterion.Id)
  - `NumericScore` (decimal(9,2), nullable)
  - `StringValue` (nvarchar(max), nullable)
  - `IsNotApplicable` (bit)
  - `NotApplicableReason` (nvarchar(500), nullable)
  - `Remarks` (nvarchar(max), nullable)
  - `AttachmentFileId` (Guid, nullable, FK -> FileAttachment.Id)
  - `AttachmentFileName` (nvarchar(255), nullable)
- **`FileAttachment`**:
  - `Id` (Guid, PK)
  - `TenantId`, `SchoolId`, `BranchId` (Guid, FK)
  - `FileName` (nvarchar(255))
  - `ContentType` (nvarchar(100))
  - `FileSize` (bigint)
  - `StoragePath` (nvarchar(1000))
  - `UploadedByEmail` (nvarchar(256), nullable)

### 2.3 Task Recurrence & Execution

```mermaid
erDiagram
    AssignmentPlan ||--o{ TaskOccurrence : generates
    TaskOccurrence ||--o{ AssessmentInstance : contains
    AssessmentInstance ||--o{ AssessmentResponse : records
```

- **`AssignmentPlan`**:
  - `Id` (Guid, PK)
  - `TenantId`, `SchoolId`, `BranchId` (Guid, FK)
  - `TemplateId` (Guid, FK -> AssessmentTemplate.Id)
  - `AssigneeUserId` (Guid, FK -> ApplicationUser.Id)
  - `Title` (nvarchar(250))
  - `Instructions` (nvarchar(max), nullable)
  - `TargetType` (AssessmentTargetType: Teacher, Student, Class, ClassSubject, Activity)
  - `ScopeDescription` (nvarchar(250), nullable)
  - `TargetScopeJson` (nvarchar(max), nullable)
  - `ExecutionMode` (nvarchar(50): Single, Batch)
  - `Priority` (nvarchar(50): Low, Medium, High, Urgent)
  - `Status` (nvarchar(50): Active, Paused, Completed, Cancelled)
  - `Frequency` (RecurrenceFrequency: OneTime, Daily, Weekly, Monthly, Quarterly, Custom)
  - `RecurrenceRuleJson` (nvarchar(max), nullable)
  - `StartDate`, `EndDate` (datetime2)
  - `DueDaysOffset` (int)
  - `LastOccurrenceDate`, `NextOccurrenceDate` (datetime2, nullable)
  - `IsActive` (bit)
  - `TargetTeacherUserId` (Guid, nullable)
  - `SupervisorUserId` (Guid, nullable)
  - `AcademicSessionId`, `GradeClassId`, `ClassSectionId`, `SubjectId` (Guid, nullable)
  - `RowVersion` (rowversion concurrency token)
- **`TaskOccurrence`**:
  - `Id` (Guid, PK)
  - `TenantId`, `SchoolId`, `BranchId` (Guid, FK)
  - `AssignmentPlanId` (Guid, FK -> AssignmentPlan.Id)
  - `AssigneeUserId` (Guid, FK -> ApplicationUser.Id)
  - `TemplateVersionId` (Guid, FK -> TemplateVersion.Id)
  - `Title` (nvarchar(250))
  - `TargetDisplayName` (nvarchar(250))
  - `ScheduledDate` (datetime2)
  - `DueDate` (datetime2)
  - `Status` (TaskOccurrenceStatus: Scheduled, InProgress, Submitted, UnderReview, Approved, Returned, Cancelled)
  - `Priority` (nvarchar(50), nullable)
  - `ExecutionMode` (nvarchar(50), nullable)
  - `BatchProgress` (nvarchar(50), nullable)
  - `SupervisorUserId` (Guid, nullable)
  - `SupervisorName` (nvarchar(200), nullable)
  - `Remarks` (nvarchar(max), nullable)
  - `RejectionReason` (nvarchar(max), nullable)
  - `SubmittedAtUtc`, `ApprovedAtUtc` (datetime2, nullable)
  - `AcademicSessionId`, `ClassSectionId`, `SubjectId` (Guid, nullable)
  - `IdempotencyKey` (nvarchar(150), Unique)
  - `RowVersion` (rowversion concurrency token)
- **`AssessmentInstance`**:
  - `Id` (Guid, PK)
  - `TenantId`, `SchoolId`, `BranchId` (Guid, FK)
  - `TaskOccurrenceId` (Guid, FK -> TaskOccurrence.Id)
  - `TemplateVersionId` (Guid, FK -> TemplateVersion.Id)
  - `TargetId` (Guid) — ID of target Student, Teacher, or Class
  - `TargetType` (AssessmentTargetType)
  - `EvaluatorUserId` (Guid, FK -> ApplicationUser.Id)
  - `Status` (AssessmentStatus: Draft, Submitted, UnderReview, Approved, Returned)
  - `RawTotalScore` (decimal(9,2), nullable)
  - `MaxPossibleScore` (decimal(9,2), nullable)
  - `NormalizedPercentage` (decimal(5,2), nullable)
  - `Remarks` (nvarchar(max), nullable)
  - `SubmittedAtUtc`, `ApprovedAtUtc` (datetime2, nullable)
  - `RowVersion` (rowversion concurrency token)
- **`AssessmentResponse`**:
  - `Id` (Guid, PK)
  - `TenantId` (Guid, FK)
  - `AssessmentInstanceId` (Guid, FK -> AssessmentInstance.Id)
  - `CriterionId` (Guid, FK -> TemplateCriterion.Id)
  - `NumericScore` (decimal(9,2), nullable)
  - `StringValue` (nvarchar(max), nullable)
  - `IsNotApplicable` (bit)
  - `NotApplicableReason` (nvarchar(500), nullable)
  - `Remarks` (nvarchar(max), nullable)
  - `AttachmentFileId` (Guid, nullable)
  - `AttachmentFileName` (nvarchar(255), nullable)

---

## 3. Database Indexes & Constraints

1. **Composite Tenant Indexes**:
   - `IX_Schools_TenantId_Code` (Unique)
   - `IX_Branches_TenantId_SchoolId_Code` (Unique)
   - `IX_Students_TenantId_BranchId_RollNumber` (Unique per branch/session)
   - `IX_TaskOccurrences_TenantId_BranchId_DueDate_Status`
   - `IX_TaskOccurrences_IdempotencyKey` (Unique)
2. **Template Indexes**:
   - `IX_TemplateCriteria_TemplateVersionId_ParentId_DisplayOrder`
3. **Assessment Responses**:
   - `IX_AssessmentResponses_AssessmentInstanceId_CriterionId` (Unique)
4. **Soft Deletion & Auditing**:
   - Every domain entity inherits from `AuditableEntity` (`CreatedAtUtc`, `CreatedBy`, `LastModifiedAtUtc`, `LastModifiedBy`, `IsDeleted`, `DeletedAtUtc`).
