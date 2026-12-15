using EduScope.Contracts.Academic;
using EduScope.Contracts.Audit;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Reports;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Notifications;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;

namespace EduScope.Web.Services;

public interface IEduScopeApiClient
{
    // Auth
    Task<ApiResponse<LoginResponse>?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    // Tasks
    Task<IReadOnlyList<TaskDto>> GetTasksAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TaskDto>> GetTasksFilteredAsync(string? tab = null, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken cancellationToken = default);
    Task<TaskDto?> GetTaskByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<TaskDetailDto?> GetTaskDetailsAsync(string id, CancellationToken cancellationToken = default);
    Task<TaskDetailDto?> GetTaskDetailsAsync(string id, Guid? instanceId, CancellationToken cancellationToken = default)
        => GetTaskDetailsAsync(id, cancellationToken);
    Task<StudentBatchRosterDto?> GetTaskTargetsAsync(Guid id, CancellationToken cancellationToken = default);

    // Organizations / Tenants
    Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default);
    Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<OrganizationDto>?> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default);
    Task<TenantUsageDto?> GetTenantUsageAsync(Guid id, CancellationToken cancellationToken = default);

    // Schools & Branches
    Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<SchoolDto>?> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<SchoolDto>?> UpdateSchoolApprovalPolicyAsync(Guid schoolId, string approvalMode, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolDto>?>(null);
    Task<ApiResponse<SchoolDto>?> UpdateSchoolReleasePolicyAsync(Guid schoolId, string observationReleaseMode, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolDto>?>(null);
    Task<SchoolSettingsDto?> GetSchoolSettingsAsync(Guid schoolId, CancellationToken cancellationToken = default)
        => Task.FromResult<SchoolSettingsDto?>(null);
    Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolProfileAsync(Guid schoolId, UpdateSchoolProfileRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolSettingsDto>?>(null);
    Task<ApiResponse<SchoolSettingsDto>?> UploadSchoolLogoAsync(Guid schoolId, Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolSettingsDto>?>(null);
    Task<ApiResponse<SchoolSettingsDto>?> RemoveSchoolLogoAsync(Guid schoolId, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolSettingsDto>?>(null);
    Task<(byte[] bytes, string contentType, string fileName)?> DownloadSchoolLogoAsync(Guid schoolId, CancellationToken cancellationToken = default)
        => Task.FromResult<(byte[] bytes, string contentType, string fileName)?>(null);
    Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolDeadlinesPolicyAsync(Guid schoolId, UpdateSchoolDeadlinesPolicyRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolSettingsDto>?>(null);
    Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolNotificationPolicyAsync(Guid schoolId, UpdateSchoolNotificationPolicyRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolSettingsDto>?>(null);
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<BranchDto>?> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default);

    // Packages
    Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<PackageDto>?> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default);
    Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default);

    // Subscriptions
    Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<SubscriptionDto?> GetActiveSubscriptionAsync(CancellationToken cancellationToken = default);
    Task<ApiResponse<SubscriptionDto>?> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default);
    Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default);

    // Academic Structure
    Task<AcademicStructureSummaryDto?> GetAcademicSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AcademicSessionDto>> GetAcademicSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<AcademicSessionDto?> GetAcademicSessionByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AcademicSessionDto>?> CreateAcademicSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AcademicSessionDto>?> UpdateAcademicSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default);
    Task<bool> SetCurrentAcademicSessionAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<GradeClassDto>?> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<ClassSectionDto>?> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<SubjectDto>?> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<TeacherSubjectMappingDto>?> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default);

    // Staff
    Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default);
    Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ApiResponse<StaffDto>?> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<StaffDto>?> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<StaffDto>?> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<StaffDto>?> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<AdminPasswordResetLinkResponse>?> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ApiResponse<object>?> AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<object>?> CompletePasswordResetAsync(CompletePasswordResetRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ApiResponse<UserScopeGrantDto>?> CreateScopeGrantAsync(Guid userId, CreateScopeGrantRequest request, CancellationToken cancellationToken = default);
    Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default);

    // Students
    Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? sectionId = null, string? search = null, CancellationToken cancellationToken = default);
    Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<StudentDto>?> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<StudentDto>?> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default);
    Task<ApiResponse<StudentEnrollmentDto>?> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<StudentEnrollmentDto>?> TransferStudentSectionAsync(Guid studentId, Guid enrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<StudentEnrollmentDto>?> WithdrawStudentAsync(Guid studentId, Guid enrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default);
    Task<ClassSectionRosterDto?> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default);

    // Coordinator Scopes
    Task<CoordinatorScopeSummaryDto?> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<CoordinatorScopeSummaryDto?> GetMyCoordinatorScopeAsync(Guid? branchId = null, CancellationToken cancellationToken = default);

    // Phase 4 Templates & Criteria
    Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(Guid? schoolId = null, Guid? branchId = null, TemplateType? type = null, CancellationToken cancellationToken = default);
    Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssessmentTemplateDto>?> CreateTemplateAsync(CreateTemplateRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssessmentTemplateDto>?> UpdateTemplateAsync(Guid id, UpdateTemplateRequest request, CancellationToken cancellationToken = default);
    Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TemplateVersionDto>> GetTemplateVersionsAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<TemplateVersionDto?> GetTemplateVersionDetailsAsync(Guid templateId, Guid versionId, CancellationToken cancellationToken = default);
    Task<TemplateVersionDto?> GetPublishedTemplateVersionAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<ApiResponse<TemplateVersionDto>?> PublishTemplateVersionAsync(Guid templateId, Guid versionId, PublishTemplateVersionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TemplateVersionDto>?> CreateNewTemplateVersionAsync(Guid templateId, CreateNewVersionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TemplateCriterionDto>?> AddCriterionAsync(Guid templateId, Guid versionId, CreateCriterionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TemplateCriterionDto>?> UpdateCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, UpdateCriterionRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, CancellationToken cancellationToken = default);
    Task<bool> MoveCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, MoveCriterionRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TemplateVersionDto>?> SaveTemplateHierarchyAsync(Guid templateId, Guid versionId, SaveTemplateHierarchyRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<TemplateVersionDto>?>(null);
    Task<ScoreCalculationPreviewResponse?> PreviewCalculateScoreAsync(ScoreCalculationPreviewRequest request, CancellationToken cancellationToken = default);

    // Phase 4 Teacher Forms
    Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(Guid? branchId = null, Guid? teacherUserId = null, string? status = null, CancellationToken cancellationToken = default);
    Task<TeacherFormDto?> GetTeacherFormByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<TeacherFormDto>?> AssignTeacherFormAsync(AssignTeacherFormRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TeacherFormDto>?> SaveTeacherFormDraftAsync(Guid id, SaveTeacherFormDraftRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TeacherFormDto>?> SubmitTeacherFormAsync(Guid id, SubmitTeacherFormRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<TeacherFormDto>?> ReviewTeacherFormAsync(Guid id, string? reviewRemarks = null, CancellationToken cancellationToken = default);

    // Phase 5 Assignments
    Task<IReadOnlyList<AssignmentPlanDto>> GetAssignmentPlansAsync(AssignmentPlanFilter? filter = null, CancellationToken cancellationToken = default);
    Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> CreateAssignmentPlanAsync(CreateAssignmentPlanRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> UpdateAssignmentPlanAsync(Guid id, UpdateAssignmentPlanRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> PauseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> ResumeAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> ReassignCoordinatorAsync(Guid id, ReassignCoordinatorRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssignmentPlanDto>?> CloseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<GenerateDueOccurrencesResult>?> GenerateDueOccurrencesAsync(GenerateDueOccurrencesRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ScheduleEventDto>> GetPlannerScheduleAsync(DateTime? start = null, DateTime? end = null, Guid? branchId = null, Guid? assigneeId = null, CancellationToken cancellationToken = default);

    // Phase 5 Assessment Execution
    Task<IReadOnlyList<AssessmentInstanceDto>> GetAssessmentsAsync(string? status = null, Guid? branchId = null, Guid? evaluatorUserId = null, string? targetType = null, CancellationToken cancellationToken = default);
    Task<AssessmentInstanceDto?> GetAssessmentByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssessmentInstanceDto>?> SaveAssessmentDraftAsync(Guid id, SaveAssessmentDraftRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssessmentInstanceDto>?> SubmitAssessmentAsync(Guid id, SubmitAssessmentRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<int>?> BatchSaveDraftAsync(BatchSaveDraftRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<int>?> BatchSubmitAsync(BatchSubmitRequest request, CancellationToken cancellationToken = default);

    // Phase 5 Reviews
    Task<IReadOnlyList<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter? filter = null, CancellationToken cancellationToken = default);
    Task<ApiResponse<ReviewDetailDto>?> GetReviewDetailAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<ReviewDetailDto>?>(null);
    Task<ApiResponse<AssessmentInstanceDto>?> ApproveAssessmentAsync(Guid id, ApproveAssessmentRequest request, CancellationToken cancellationToken = default);
    Task<ApiResponse<AssessmentInstanceDto>?> ReturnAssessmentAsync(Guid id, ReturnAssessmentRequest request, CancellationToken cancellationToken = default);

    // Dashboard
    Task<DashboardSummaryDto?> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<DashboardSummaryDto?>(null);
    Task<DashboardAnalyticsApiResult> GetDashboardAnalyticsAsync(DashboardAnalyticsFilterRequest? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult(new DashboardAnalyticsApiResult { Success = false, StatusCode = 501, ErrorMessage = "Not implemented." });

    // Phase 6.2 Observations Release & Teacher Feedback
    Task<IReadOnlyList<ObservationSummaryDto>> GetObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ObservationSummaryDto>>(Array.Empty<ObservationSummaryDto>());
    Task<IReadOnlyList<ObservationSummaryDto>> GetAwaitingReleaseObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ObservationSummaryDto>>(Array.Empty<ObservationSummaryDto>());
    Task<IReadOnlyList<ObservationSummaryDto>> GetSupervisoryObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ObservationSummaryDto>>(Array.Empty<ObservationSummaryDto>());
    Task<ApiResponse<ObservationDetailDto>?> GetObservationDetailAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<ObservationDetailDto>?>(null);
    Task<ApiResponse<ObservationSummaryDto>?> ReleaseObservationAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<ObservationSummaryDto>?>(null);
    Task<ApiResponse<ObservationDetailDto>?> AcknowledgeObservationAsync(Guid id, AcknowledgeObservationRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<ObservationDetailDto>?>(null);

    // Phase 6.3 Corrective Actions Tracker
    Task<CorrectiveActionBoardDto?> GetCorrectiveActionsBoardAsync(CorrectiveActionFilter? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult<CorrectiveActionBoardDto?>(null);
    Task<IReadOnlyList<CorrectiveActionSummaryDto>> GetMyCorrectiveActionsAsync(CorrectiveActionFilter? filter = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<CorrectiveActionSummaryDto>>(Array.Empty<CorrectiveActionSummaryDto>());
    Task<IReadOnlyList<CorrectiveActionSummaryDto>> GetCorrectiveActionsByAssessmentAsync(Guid assessmentInstanceId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<CorrectiveActionSummaryDto>>(Array.Empty<CorrectiveActionSummaryDto>());
    Task<IReadOnlyList<CorrectiveActionAssigneeOptionDto>> GetEligibleCorrectiveActionAssigneesAsync(Guid? branchId = null, Guid? assessmentInstanceId = null, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<CorrectiveActionAssigneeOptionDto>>(Array.Empty<CorrectiveActionAssigneeOptionDto>());
    Task<ApiResponse<CorrectiveActionDetailDto>?> GetCorrectiveActionDetailAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> CreateCorrectiveActionAsync(CreateCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> UpdateCorrectiveActionAsync(Guid id, UpdateCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> AssignCorrectiveActionAsync(Guid id, AssignCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> StartCorrectiveActionAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> AddCorrectiveActionUpdateAsync(Guid id, AddCorrectiveActionUpdateRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> SubmitCorrectiveActionAsync(Guid id, SubmitCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> VerifyCorrectiveActionAsync(Guid id, VerifyCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> ReturnCorrectiveActionAsync(Guid id, ReturnCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> ReopenCorrectiveActionAsync(Guid id, ReopenCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<CorrectiveActionDetailDto>?> CancelCorrectiveActionAsync(Guid id, CancelCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionDetailDto>?>(null);
    Task<ApiResponse<EduScope.Contracts.Storage.FileUploadResponseDto>?> UploadAttachmentAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<EduScope.Contracts.Storage.FileUploadResponseDto>?>(null);
    Task<(byte[] bytes, string contentType, string fileName)?> DownloadCorrectiveActionEvidenceAsync(Guid correctiveActionId, Guid fileId, CancellationToken cancellationToken = default)
        => Task.FromResult<(byte[] bytes, string contentType, string fileName)?>(null);
    Task<(byte[] bytes, string contentType, string fileName)?> DownloadAttachmentAsync(Guid fileId, bool inline = false, CancellationToken cancellationToken = default)
        => Task.FromResult<(byte[] bytes, string contentType, string fileName)?>(null);
    Task<ApiResponse<object>?> DeleteAttachmentAsync(Guid fileId, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<object>?>(null);

    // Phase 7.1 Reporting Engine & Aggregations
    Task<ApiResponse<ReportFilterMetadataDto>?> GetReportFilterMetadataAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<ReportFilterMetadataDto>?>(null);
    Task<ApiResponse<SchoolAssessmentSummaryReportDto>?> GetAssessmentSummaryReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolAssessmentSummaryReportDto>?>(null);
    Task<ApiResponse<CoordinatorWorkloadReportDto>?> GetCoordinatorWorkloadReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CoordinatorWorkloadReportDto>?>(null);
    Task<ApiResponse<TeacherObservationReportDto>?> GetTeacherObservationReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<TeacherObservationReportDto>?>(null);
    Task<ApiResponse<StudentAssessmentReportDto>?> GetStudentAssessmentReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<StudentAssessmentReportDto>?>(null);
    Task<ApiResponse<CorrectiveActionReportDto>?> GetCorrectiveActionReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<CorrectiveActionReportDto>?>(null);
    Task<ApiResponse<SchoolComparisonReportDto>?> GetSchoolComparisonReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SchoolComparisonReportDto>?>(null);

    // Phase 7.2 Server-Side Document Export
    Task<ReportExportApiResponse> ExportReportAsync(string reportKey, string format, ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult(new ReportExportApiResponse { Success = false, StatusCode = 501, ErrorMessage = "Not implemented." });

    // Phase 8.1 Notifications & Alert Dispatcher
    Task<ApiResponse<NotificationSummaryDto>?> GetNotificationSummaryAsync(int take = 8, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<NotificationSummaryDto>?>(null);
    Task<ApiResponse<int>?> GetNotificationUnreadCountAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<int>?>(null);
    Task<ApiResponse<NotificationListResponse>?> GetNotificationsAsync(string filter = "all", int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<NotificationListResponse>?>(null);
    Task<ApiResponse<MarkNotificationReadResponse>?> MarkNotificationAsReadAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<MarkNotificationReadResponse>?>(null);
    Task<ApiResponse<MarkAllNotificationsReadResponse>?> MarkAllNotificationsAsReadAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<MarkAllNotificationsReadResponse>?>(null);
    Task<NotificationOpenApiResult> ResolveNotificationOpenAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(new NotificationOpenApiResult { StatusCode = 501 });

    // Phase 8.4 Audit Trail & Support Access
    Task<ApiResponse<AuditLogPageResponse>?> GetAuditLogsAsync(AuditFilterRequest filter, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<AuditLogPageResponse>?>(null);
    Task<ApiResponse<AuditFilterOptionsDto>?> GetAuditFilterOptionsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<AuditFilterOptionsDto>?>(null);
    Task<ApiResponse<SupportSessionDto>?> StartSupportSessionAsync(StartSupportSessionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SupportSessionDto>?>(null);
    Task<ApiResponse<SupportSessionDto>?> EndSupportSessionAsync(Guid sessionId, EndSupportSessionRequest? request = null, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SupportSessionDto>?>(null);
    Task<ApiResponse<SupportSessionDto?>?> GetActiveSupportSessionAsync(Guid? sessionId = null, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<SupportSessionDto?>?>(null);
    Task<ApiResponse<IReadOnlyList<SupportSessionDto>>?> GetRecentSupportSessionsAsync(int take = 20, CancellationToken cancellationToken = default)
        => Task.FromResult<ApiResponse<IReadOnlyList<SupportSessionDto>>?>(null);
}

public sealed class NotificationOpenApiResult
{
    public int StatusCode { get; init; }
    public NotificationOpenResolutionDto? Data { get; init; }
}

public sealed class DashboardAnalyticsApiResult
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public DashboardAnalyticsDto? Data { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class ReportExportApiResponse
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public string? ErrorMessage { get; init; }
    public byte[] Content { get; init; } = Array.Empty<byte>();
    public string ContentType { get; init; } = "application/octet-stream";
    public string FileName { get; init; } = "EduScope_Report";
}
