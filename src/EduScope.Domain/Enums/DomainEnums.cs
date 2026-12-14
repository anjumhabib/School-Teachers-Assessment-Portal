namespace EduScope.Domain.Enums;

public enum TenantStatus
{
    Active = 1,
    Trial = 2,
    Suspended = 3,
    Archived = 4
}

public enum SubscriptionStatus
{
    Trial = 1,
    Active = 2,
    PastDue = 3,
    Grace = 4,
    Suspended = 5,
    Cancelled = 6,
    Expired = 7
}

public enum BillingCycle
{
    Monthly = 1,
    Annual = 2
}

public enum LimitKey
{
    MaxSchools = 1,
    MaxBranches = 2,
    MaxActiveUsers = 3,
    MaxTeachers = 4,
    MaxCoordinators = 5,
    MaxEnrolledStudents = 6,
    MaxStorageBytes = 7,
    MaxAssessmentsPerMonth = 8,
    MaxReportsPerMonth = 9
}

public enum FeatureKey
{
    AdvancedRubrics = 1,
    MultiTierApprovals = 2,
    TeacherForms = 3,
    Analytics = 4,
    DocxExport = 5,
    PdfExport = 6,
    CustomBranding = 7,
    MultiSchoolComparison = 8,
    EvidenceUploads = 9
}

public enum AssessmentTargetType
{
    Teacher = 1,
    Student = 2,
    Class = 3,
    ClassSubject = 4,
    Activity = 5
}

public enum CriterionResponseType
{
    Rating1To5 = 1,
    YesNo = 2,
    Percentage = 3,
    NumericMarks = 4,
    Choice = 5,
    RemarksOnly = 6,
    EvidenceUpload = 7,
    MultipleChoice = 8,
    ShortText = 9,
    LongText = 10,
    Date = 11,
    Informational = 12
}

public enum CriterionScoringMode
{
    NoneGroup = 1,
    Direct = 2,
    Derived = 3,
    Hybrid = 4
}

public enum TemplateStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

public enum TemplateType
{
    Assessment = 1,
    TeacherForm = 2
}

public enum TeacherFormStatus
{
    Draft = 1,
    Submitted = 2,
    UnderReview = 3,
    Reviewed = 4
}

public enum RecurrenceFrequency
{
    OneTime = 1,
    Daily = 2,
    Weekly = 3,
    Monthly = 4,
    Quarterly = 5,
    Custom = 6
}

public enum TaskOccurrenceStatus
{
    Scheduled = 1,
    InProgress = 2,
    Submitted = 3,
    UnderReview = 4,
    Approved = 5,
    Returned = 6,
    Cancelled = 7
}

public enum AssessmentStatus
{
    Draft = 1,
    Submitted = 2,
    UnderReview = 3,
    Approved = 4,
    Returned = 5
}

public enum SystemRole
{
    PlatformAdmin = 1,
    Owner = 2,
    Principal = 3,
    AcademicHead = 4,
    BranchManager = 5,
    SeniorCoordinator = 6,
    Coordinator = 7,
    HOD = 8,
    Teacher = 9,
    SchoolAdmin = 10,
    ManagementViewer = 11
}

public enum ActionPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum ActionStatus
{
    Open = 1,
    InProgress = 2,
    UnderReview = 3,
    Resolved = 4,
    Closed = 5,
    ReturnedForWork = 6,
    Cancelled = 7
}

public enum CorrectiveActionUpdateType
{
    ProgressNote = 1,
    EvidenceAdded = 2,
    SubmittedForVerification = 3,
    ReturnedForWork = 4,
    VerifiedAndClosed = 5,
    Reopened = 6,
    Cancelled = 7,
    Reassigned = 8,
    DetailsUpdated = 9,
    SupervisorComment = 10
}

public enum EnrollmentStatus
{
    Active = 1,
    Promoted = 2,
    Transferred = 3,
    Withdrawn = 4
}

public enum ApprovalMode
{
    SingleTier = 1,
    TwoTier = 2
}

public enum ApprovalDecision
{
    Approved = 1,
    Returned = 2
}

public enum ObservationReleaseMode
{
    AutoOnApproval = 1,
    ManualRelease = 2
}

public enum NotificationType
{
    AssignmentCreated = 1,
    AssignmentReassigned = 2,
    AssignmentDueSoon = 3,
    AssignmentOverdue = 4,
    ReviewAwaitingAction = 5,
    AssessmentReturned = 6,
    AssessmentApproved = 7,
    ObservationReleased = 8,
    ObservationAcknowledgementReminder = 9,
    CorrectiveActionAssigned = 10,
    CorrectiveActionReassigned = 11,
    CorrectiveActionSubmitted = 12,
    CorrectiveActionReturned = 13,
    CorrectiveActionVerified = 14,
    CorrectiveActionDueSoon = 15,
    CorrectiveActionOverdue = 16
}

public enum NotificationChannel
{
    InApp = 1,
    Email = 2
}

public enum NotificationDeliveryState
{
    Pending = 1,
    Processing = 2,
    Delivered = 3,
    FailedRetryable = 4,
    FailedPermanent = 5,
    Disabled = 6
}

public enum NotificationFailureCategory
{
    None = 0,
    TransientNetwork = 1,
    ProviderRateLimited = 2,
    InvalidRecipient = 3,
    ConfigurationError = 4,
    UnexpectedError = 5
}
