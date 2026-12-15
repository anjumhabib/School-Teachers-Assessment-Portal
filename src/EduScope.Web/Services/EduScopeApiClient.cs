using System.Net.Http.Json;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Audit;
using EduScope.Contracts.Auth;
using EduScope.Contracts.Common;
using EduScope.Contracts.Dashboard;
using EduScope.Contracts.Notifications;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Packages;
using EduScope.Contracts.Quality;
using EduScope.Contracts.Reports;
using EduScope.Contracts.Storage;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Students;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tasks;
using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Enums;

namespace EduScope.Web.Services;

public class EduScopeApiClient : IEduScopeApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<EduScopeApiClient> _logger;

    public EduScopeApiClient(HttpClient httpClient, ILogger<EduScopeApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ApiResponse<LoginResponse>?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/auth/login", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to call /api/v1/auth/login");
            return ApiResponse<LoginResponse>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<TaskDto>> GetTasksAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<TaskDto>>>("/api/v1/tasks", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<TaskDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch tasks from EduScope API");
            return Array.Empty<TaskDto>();
        }
    }

    public async Task<TaskDto?> GetTaskByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/tasks/{Uri.EscapeDataString(id)}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TaskDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch task '{Id}' from EduScope API", id);
            return null;
        }
    }

    public async Task<IReadOnlyList<TaskDto>> GetTasksFilteredAsync(string? tab = null, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (!string.IsNullOrEmpty(tab)) query.Add($"tab={Uri.EscapeDataString(tab)}");
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (assigneeUserId.HasValue) query.Add($"assigneeUserId={assigneeUserId.Value}");

            var qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<TaskDto>>>($"/api/v1/tasks{qs}", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<TaskDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch filtered tasks from EduScope API");
            return Array.Empty<TaskDto>();
        }
    }

    public Task<TaskDetailDto?> GetTaskDetailsAsync(string id, CancellationToken cancellationToken = default)
        => GetTaskDetailsAsync(id, null, cancellationToken);

    public async Task<TaskDetailDto?> GetTaskDetailsAsync(string id, Guid? instanceId, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"/api/v1/tasks/{Uri.EscapeDataString(id)}/details";
            if (instanceId.HasValue && instanceId.Value != Guid.Empty)
            {
                url += $"?instanceId={instanceId.Value}";
            }
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<TaskDetailDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch task details for '{Id}' from EduScope API", id);
            return null;
        }
    }

    public async Task<StudentBatchRosterDto?> GetTaskTargetsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/tasks/{id}/targets", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<StudentBatchRosterDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch task targets for '{Id}' from EduScope API", id);
            return null;
        }
    }


    public async Task<IReadOnlyList<OrganizationDto>> GetOrganizationsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<OrganizationDto>>>("/api/v1/organizations", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<OrganizationDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch organizations");
            return Array.Empty<OrganizationDto>();
        }
    }

    public async Task<OrganizationDetailDto?> GetOrganizationByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/organizations/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<OrganizationDetailDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch organization '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<OrganizationDto>?> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/organizations", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<OrganizationDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create organization");
            return ApiResponse<OrganizationDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> UpdateTenantStatusAsync(Guid id, UpdateTenantStatusRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/organizations/{id}/status", request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update tenant status '{Id}'", id);
            return false;
        }
    }

    public async Task<TenantUsageDto?> GetTenantUsageAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<TenantUsageDto>>($"/api/v1/organizations/{id}/usage", cancellationToken);
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch usage for organization '{Id}'", id);
            return null;
        }
    }

    public async Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = tenantId.HasValue ? $"/api/v1/schools?tenantId={tenantId.Value}" : "/api/v1/schools";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<SchoolDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<SchoolDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch schools");
            return Array.Empty<SchoolDto>();
        }
    }

    public async Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/schools/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<SchoolDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch school '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<SchoolDto>?> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/schools", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create school");
            return ApiResponse<SchoolDto>.Fail(ex.Message);
        }
    }

    public async Task<SchoolSettingsDto?> GetSchoolSettingsAsync(Guid schoolId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/schools/{schoolId}/settings", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get school settings for '{SchoolId}'", schoolId);
            return null;
        }
    }

    public async Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolProfileAsync(Guid schoolId, UpdateSchoolProfileRequest request, CancellationToken cancellationToken = default)
        => await PutSchoolSettingsAsync($"/api/v1/schools/{schoolId}/profile", request, cancellationToken);

    public async Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolDeadlinesPolicyAsync(Guid schoolId, UpdateSchoolDeadlinesPolicyRequest request, CancellationToken cancellationToken = default)
        => await PutSchoolSettingsAsync($"/api/v1/schools/{schoolId}/deadlines-policy", request, cancellationToken);

    public async Task<ApiResponse<SchoolSettingsDto>?> UpdateSchoolNotificationPolicyAsync(Guid schoolId, UpdateSchoolNotificationPolicyRequest request, CancellationToken cancellationToken = default)
        => await PutSchoolSettingsAsync($"/api/v1/schools/{schoolId}/notification-policy", request, cancellationToken);

    public async Task<ApiResponse<SchoolSettingsDto>?> UploadSchoolLogoAsync(Guid schoolId, Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            using var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
            content.Add(streamContent, "file", fileName);

            var response = await _httpClient.PostAsync($"/api/v1/schools/{schoolId}/logo", content, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SchoolSettingsDto>.Fail($"Logo upload failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upload logo for school '{SchoolId}'", schoolId);
            return ApiResponse<SchoolSettingsDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<SchoolSettingsDto>?> RemoveSchoolLogoAsync(Guid schoolId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/schools/{schoolId}/logo", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SchoolSettingsDto>.Fail($"Logo removal failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove logo for school '{SchoolId}'", schoolId);
            return ApiResponse<SchoolSettingsDto>.Fail(ex.Message);
        }
    }

    public async Task<(byte[] bytes, string contentType, string fileName)?> DownloadSchoolLogoAsync(Guid schoolId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/schools/{schoolId}/logo", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/png";
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? "school-logo.png";
            return (bytes, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to download logo for school '{SchoolId}'", schoolId);
            return null;
        }
    }

    private async Task<ApiResponse<SchoolSettingsDto>?> PutSchoolSettingsAsync<TReq>(string url, TReq request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync(url, request, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SchoolSettingsDto>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolSettingsDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to PUT school settings to '{Url}'", url);
            return ApiResponse<SchoolSettingsDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<SchoolDto>?> UpdateSchoolApprovalPolicyAsync(Guid schoolId, string approvalMode, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync(
                $"/api/v1/schools/{schoolId}/approval-policy",
                new UpdateSchoolApprovalPolicyRequest(approvalMode),
                cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update approval policy for school '{SchoolId}'", schoolId);
            return ApiResponse<SchoolDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<SchoolDto>?> UpdateSchoolReleasePolicyAsync(Guid schoolId, string observationReleaseMode, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync(
                $"/api/v1/schools/{schoolId}/release-policy",
                new UpdateSchoolReleasePolicyRequest(observationReleaseMode),
                cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<SchoolDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update observation release policy for school '{SchoolId}'", schoolId);
            return ApiResponse<SchoolDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (schoolId.HasValue) query.Add($"schoolId={schoolId.Value}");
            if (tenantId.HasValue) query.Add($"tenantId={tenantId.Value}");
            var url = "/api/v1/branches" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<BranchDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<BranchDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch branches");
            return Array.Empty<BranchDto>();
        }
    }

    public async Task<ApiResponse<BranchDto>?> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/branches", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<BranchDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create branch");
            return ApiResponse<BranchDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<PackageDto>> GetPackagesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = includeInactive ? "/api/v1/packages?includeInactive=true" : "/api/v1/packages";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<PackageDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<PackageDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch packages");
            return Array.Empty<PackageDto>();
        }
    }

    public async Task<PackageDto?> GetPackageByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/packages/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;

            var result = await response.Content.ReadFromJsonAsync<ApiResponse<PackageDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch package '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<PackageDto>?> CreatePackageAsync(CreatePackageRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/packages", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<PackageDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create package");
            return ApiResponse<PackageDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> PublishPackageVersionAsync(Guid packageId, Guid versionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/packages/{packageId}/versions/{versionId}/publish", null, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish package version");
            return false;
        }
    }

    public async Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = tenantId.HasValue ? $"/api/v1/subscriptions?tenantId={tenantId.Value}" : "/api/v1/subscriptions";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<SubscriptionDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<SubscriptionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch subscriptions");
            return Array.Empty<SubscriptionDto>();
        }
    }

    public async Task<SubscriptionDto?> GetActiveSubscriptionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<SubscriptionDto>>("/api/v1/subscriptions/current", cancellationToken);
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch current subscription");
            return null;
        }
    }

    public async Task<ApiResponse<SubscriptionDto>?> AssignSubscriptionAsync(AssignSubscriptionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/subscriptions", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<SubscriptionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign subscription");
            return ApiResponse<SubscriptionDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> UpdateSubscriptionStatusAsync(Guid id, UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/subscriptions/{id}/status", request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update subscription status");
            return false;
        }
    }

    #region Academic Structure

    public async Task<AcademicStructureSummaryDto?> GetAcademicSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/academic/summary?branchId={branchId.Value}" : "/api/v1/academic/summary";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<AcademicStructureSummaryDto>>(url, cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch academic summary");
            return null;
        }
    }

    public async Task<IReadOnlyList<AcademicSessionDto>> GetAcademicSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/academic/sessions?branchId={branchId.Value}" : "/api/v1/academic/sessions";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<AcademicSessionDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<AcademicSessionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch academic sessions");
            return Array.Empty<AcademicSessionDto>();
        }
    }

    public async Task<AcademicSessionDto?> GetAcademicSessionByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/academic/sessions/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch academic session '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<AcademicSessionDto>?> CreateAcademicSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/academic/sessions", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create academic session");
            return ApiResponse<AcademicSessionDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AcademicSessionDto>?> UpdateAcademicSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/academic/sessions/{id}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AcademicSessionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update academic session");
            return ApiResponse<AcademicSessionDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> SetCurrentAcademicSessionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsync($"/api/v1/academic/sessions/{id}/set-current", null, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to set academic session as current");
            return false;
        }
    }

    public async Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/academic/grades?branchId={branchId.Value}" : "/api/v1/academic/grades";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<GradeClassDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<GradeClassDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch grades");
            return Array.Empty<GradeClassDto>();
        }
    }

    public async Task<ApiResponse<GradeClassDto>?> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/academic/grades", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<GradeClassDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create grade");
            return ApiResponse<GradeClassDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (gradeId.HasValue) query.Add($"gradeId={gradeId.Value}");
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            var url = "/api/v1/academic/sections" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<ClassSectionDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<ClassSectionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch sections");
            return Array.Empty<ClassSectionDto>();
        }
    }

    public async Task<ApiResponse<ClassSectionDto>?> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/academic/sections", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<ClassSectionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create section");
            return ApiResponse<ClassSectionDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/academic/subjects?branchId={branchId.Value}" : "/api/v1/academic/subjects";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<SubjectDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<SubjectDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch subjects");
            return Array.Empty<SubjectDto>();
        }
    }

    public async Task<ApiResponse<SubjectDto>?> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/academic/subjects", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<SubjectDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create subject");
            return ApiResponse<SubjectDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (sessionId.HasValue) query.Add($"sessionId={sessionId.Value}");
            if (sectionId.HasValue) query.Add($"sectionId={sectionId.Value}");
            if (teacherId.HasValue) query.Add($"teacherId={teacherId.Value}");
            var url = "/api/v1/academic/offerings" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<TeacherSubjectMappingDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<TeacherSubjectMappingDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch teacher-subject offerings");
            return Array.Empty<TeacherSubjectMappingDto>();
        }
    }

    public async Task<ApiResponse<TeacherSubjectMappingDto>?> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/academic/offerings", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TeacherSubjectMappingDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save teacher-subject offering");
            return ApiResponse<TeacherSubjectMappingDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/academic/offerings/{id}", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete teacher-subject offering");
            return false;
        }
    }

    #endregion

    #region Staff

    public async Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (!string.IsNullOrWhiteSpace(role)) query.Add($"role={Uri.EscapeDataString(role)}");
            var url = "/api/v1/staff" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<StaffDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<StaffDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch staff list");
            return Array.Empty<StaffDto>();
        }
    }

    public async Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/staff/{userId}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch staff member '{UserId}'", userId);
            return null;
        }
    }

    public async Task<ApiResponse<StaffDto>?> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/staff", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create staff account");
            return ApiResponse<StaffDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StaffDto>?> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/staff/{userId}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update staff member");
            return ApiResponse<StaffDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StaffDto>?> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/staff/{userId}/activate", request ?? new StaffStatusChangeRequest(), cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reactivate staff member");
            return ApiResponse<StaffDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StaffDto>?> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/staff/{userId}/deactivate", request ?? new StaffStatusChangeRequest(), cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StaffDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deactivate staff member");
            return ApiResponse<StaffDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AdminPasswordResetLinkResponse>?> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/staff/{userId}/password-reset/request", null, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AdminPasswordResetLinkResponse>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to request password reset link");
            return ApiResponse<AdminPasswordResetLinkResponse>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<object>?> AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/staff/{userId}/password-reset", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<object>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset staff password");
            return ApiResponse<object>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<object>?> CompletePasswordResetAsync(CompletePasswordResetRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/auth/reset-password", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<object>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to complete password reset");
            return ApiResponse<object>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<UserScopeGrantDto>>>($"/api/v1/staff/{userId}/scopes", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<UserScopeGrantDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch scope grants for user '{UserId}'", userId);
            return Array.Empty<UserScopeGrantDto>();
        }
    }

    public async Task<ApiResponse<UserScopeGrantDto>?> CreateScopeGrantAsync(Guid userId, CreateScopeGrantRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/staff/{userId}/scopes", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<UserScopeGrantDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create scope grant");
            return ApiResponse<UserScopeGrantDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/staff/scopes/{grantId}", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to revoke scope grant");
            return false;
        }
    }

    #endregion

    #region Students

    public async Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? sectionId = null, string? search = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (sectionId.HasValue) query.Add($"sectionId={sectionId.Value}");
            if (!string.IsNullOrWhiteSpace(search)) query.Add($"search={Uri.EscapeDataString(search)}");
            var url = "/api/v1/students" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<StudentDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<StudentDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch students");
            return Array.Empty<StudentDto>();
        }
    }

    public async Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/students/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch student '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<StudentDto>?> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/students", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create/enroll student");
            return ApiResponse<StudentDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StudentDto>?> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/students/{id}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update student");
            return ApiResponse<StudentDto>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<StudentEnrollmentDto>>>($"/api/v1/students/{studentId}/enrollments", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<StudentEnrollmentDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch student enrollments");
            return Array.Empty<StudentEnrollmentDto>();
        }
    }

    public async Task<ApiResponse<StudentEnrollmentDto>?> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/students/{studentId}/enroll", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StudentEnrollmentDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enroll student");
            return ApiResponse<StudentEnrollmentDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StudentEnrollmentDto>?> TransferStudentSectionAsync(Guid studentId, Guid enrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/students/{studentId}/enrollments/{enrollmentId}/transfer", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StudentEnrollmentDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to transfer student section");
            return ApiResponse<StudentEnrollmentDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<StudentEnrollmentDto>?> WithdrawStudentAsync(Guid studentId, Guid enrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/students/{studentId}/enrollments/{enrollmentId}/withdraw", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<StudentEnrollmentDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to withdraw student");
            return ApiResponse<StudentEnrollmentDto>.Fail(ex.Message);
        }
    }

    public async Task<ClassSectionRosterDto?> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = sessionId.HasValue ? $"/api/v1/students/sections/{sectionId}/roster?sessionId={sessionId.Value}" : $"/api/v1/students/sections/{sectionId}/roster";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<ClassSectionRosterDto>>(url, cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch section roster");
            return null;
        }
    }

    #endregion

    #region Coordinator Scopes

    public async Task<CoordinatorScopeSummaryDto?> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/coordinatorscopes/summary/{userId}?branchId={branchId.Value}" : $"/api/v1/coordinatorscopes/summary/{userId}";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<CoordinatorScopeSummaryDto>>(url, cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch coordinator scope summary");
            return null;
        }
    }

    public async Task<CoordinatorScopeSummaryDto?> GetMyCoordinatorScopeAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = branchId.HasValue ? $"/api/v1/coordinatorscopes/my-scope?branchId={branchId.Value}" : "/api/v1/coordinatorscopes/my-scope";
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<CoordinatorScopeSummaryDto>>(url, cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch current user's coordinator scope");
            return null;
        }
    }

    #endregion

    #region Phase 4 Templates & Criteria

    public async Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(Guid? schoolId = null, Guid? branchId = null, TemplateType? type = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (schoolId.HasValue) query.Add($"schoolId={schoolId.Value}");
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (type.HasValue) query.Add($"type={type.Value}");
            var url = query.Count > 0 ? $"/api/v1/assessment-templates?{string.Join("&", query)}" : "/api/v1/assessment-templates";

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<AssessmentTemplateDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<AssessmentTemplateDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assessment templates");
            return Array.Empty<AssessmentTemplateDto>();
        }
    }

    public async Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<AssessmentTemplateDto>>($"/api/v1/assessment-templates/{id}", cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assessment template '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<AssessmentTemplateDto>?> CreateTemplateAsync(CreateTemplateRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessment-templates", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create assessment template");
            return ApiResponse<AssessmentTemplateDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssessmentTemplateDto>?> UpdateTemplateAsync(Guid id, UpdateTemplateRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/assessment-templates/{id}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentTemplateDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update assessment template");
            return ApiResponse<AssessmentTemplateDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/assessment-templates/{id}", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to archive assessment template");
            return false;
        }
    }

    public async Task<IReadOnlyList<TemplateVersionDto>> GetTemplateVersionsAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<TemplateVersionDto>>>($"/api/v1/assessment-templates/{templateId}/versions", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<TemplateVersionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch template versions for '{TemplateId}'", templateId);
            return Array.Empty<TemplateVersionDto>();
        }
    }

    public async Task<TemplateVersionDto?> GetTemplateVersionDetailsAsync(Guid templateId, Guid versionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<TemplateVersionDto>>($"/api/v1/assessment-templates/{templateId}/versions/{versionId}", cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch template version '{VersionId}'", versionId);
            return null;
        }
    }

    public async Task<TemplateVersionDto?> GetPublishedTemplateVersionAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<TemplateVersionDto>>($"/api/v1/assessment-templates/{templateId}/published-version", cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch published template version for '{TemplateId}'", templateId);
            return null;
        }
    }

    public async Task<ApiResponse<TemplateVersionDto>?> PublishTemplateVersionAsync(Guid templateId, Guid versionId, PublishTemplateVersionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/publish", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to publish template version");
            return ApiResponse<TemplateVersionDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TemplateVersionDto>?> CreateNewTemplateVersionAsync(Guid templateId, CreateNewVersionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/new-version", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create new template version");
            return ApiResponse<TemplateVersionDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TemplateCriterionDto>?> AddCriterionAsync(Guid templateId, Guid versionId, CreateCriterionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/criteria", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add criterion");
            return ApiResponse<TemplateCriterionDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TemplateCriterionDto>?> UpdateCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, UpdateCriterionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/criteria/{criterionId}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TemplateCriterionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update criterion");
            return ApiResponse<TemplateCriterionDto>.Fail(ex.Message);
        }
    }

    public async Task<bool> DeleteCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/criteria/{criterionId}", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete criterion");
            return false;
        }
    }

    public async Task<bool> MoveCriterionAsync(Guid templateId, Guid versionId, Guid criterionId, MoveCriterionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/criteria/{criterionId}/move", request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to move criterion");
            return false;
        }
    }

    public async Task<ApiResponse<TemplateVersionDto>?> SaveTemplateHierarchyAsync(Guid templateId, Guid versionId, SaveTemplateHierarchyRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/assessment-templates/{templateId}/versions/{versionId}/hierarchy", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TemplateVersionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save template hierarchy");
            return ApiResponse<TemplateVersionDto>.Fail(ex.Message);
        }
    }

    public async Task<ScoreCalculationPreviewResponse?> PreviewCalculateScoreAsync(ScoreCalculationPreviewRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessment-templates/preview-calculate", request, cancellationToken);
            var apiResp = await response.Content.ReadFromJsonAsync<ApiResponse<ScoreCalculationPreviewResponse>>(cancellationToken: cancellationToken);
            return apiResp?.Success == true ? apiResp.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to calculate preview score");
            return null;
        }
    }

    #endregion

    #region Phase 4 Teacher Forms

    public async Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(Guid? branchId = null, Guid? teacherUserId = null, string? status = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (teacherUserId.HasValue) query.Add($"teacherUserId={teacherUserId.Value}");
            if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={status}");
            var url = query.Count > 0 ? $"/api/v1/teacher-forms?{string.Join("&", query)}" : "/api/v1/teacher-forms";

            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<TeacherFormDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<TeacherFormDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch teacher forms");
            return Array.Empty<TeacherFormDto>();
        }
    }

    public async Task<TeacherFormDto?> GetTeacherFormByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<TeacherFormDto>>($"/api/v1/teacher-forms/{id}", cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch teacher form '{Id}'", id);
            return null;
        }
    }

    public async Task<ApiResponse<TeacherFormDto>?> AssignTeacherFormAsync(AssignTeacherFormRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/teacher-forms/assign", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign teacher form");
            return ApiResponse<TeacherFormDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TeacherFormDto>?> SaveTeacherFormDraftAsync(Guid id, SaveTeacherFormDraftRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/teacher-forms/{id}/draft", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save teacher form draft");
            return ApiResponse<TeacherFormDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TeacherFormDto>?> SubmitTeacherFormAsync(Guid id, SubmitTeacherFormRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/teacher-forms/{id}/submit", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit teacher form");
            return ApiResponse<TeacherFormDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<TeacherFormDto>?> ReviewTeacherFormAsync(Guid id, string? reviewRemarks = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/teacher-forms/{id}/review", reviewRemarks ?? string.Empty, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<TeacherFormDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to review teacher form");
            return ApiResponse<TeacherFormDto>.Fail(ex.Message);
        }
    }

    #endregion

    #region Phase 5 Assignments, Assessments & Reviews

    public async Task<IReadOnlyList<AssignmentPlanDto>> GetAssignmentPlansAsync(AssignmentPlanFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (filter?.BranchId.HasValue == true) query.Add($"BranchId={filter.BranchId.Value}");
            if (filter?.AcademicSessionId.HasValue == true) query.Add($"AcademicSessionId={filter.AcademicSessionId.Value}");
            if (filter?.TemplateId.HasValue == true) query.Add($"TemplateId={filter.TemplateId.Value}");
            if (filter?.AssigneeUserId.HasValue == true) query.Add($"AssigneeUserId={filter.AssigneeUserId.Value}");
            if (!string.IsNullOrEmpty(filter?.Status)) query.Add($"Status={Uri.EscapeDataString(filter.Status)}");
            if (!string.IsNullOrEmpty(filter?.TargetType)) query.Add($"TargetType={Uri.EscapeDataString(filter.TargetType)}");

            var qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<AssignmentPlanDto>>>($"/api/v1/assessment-assignments{qs}", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<AssignmentPlanDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assignment plans from EduScope API");
            return Array.Empty<AssignmentPlanDto>();
        }
    }

    public async Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/assessment-assignments/{id}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assignment plan '{Id}' from EduScope API", id);
            return null;
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> CreateAssignmentPlanAsync(CreateAssignmentPlanRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessment-assignments", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create assignment plan");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> UpdateAssignmentPlanAsync(Guid id, UpdateAssignmentPlanRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/assessment-assignments/{id}", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update assignment plan");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> PauseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/assessment-assignments/{id}/pause", null, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to pause assignment plan");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> ResumeAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/assessment-assignments/{id}/resume", null, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resume assignment plan");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> ReassignCoordinatorAsync(Guid id, ReassignCoordinatorRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-assignments/{id}/reassign", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reassign coordinator");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssignmentPlanDto>?> CloseAssignmentPlanAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/assessment-assignments/{id}/close", null, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssignmentPlanDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to close assignment plan");
            return ApiResponse<AssignmentPlanDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<GenerateDueOccurrencesResult>?> GenerateDueOccurrencesAsync(GenerateDueOccurrencesRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessment-schedules/generate-due", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<GenerateDueOccurrencesResult>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate due occurrences");
            return ApiResponse<GenerateDueOccurrencesResult>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<ScheduleEventDto>> GetPlannerScheduleAsync(DateTime? start = null, DateTime? end = null, Guid? branchId = null, Guid? assigneeId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (start.HasValue) query.Add($"startDate={start.Value:yyyy-MM-dd}");
            if (end.HasValue) query.Add($"endDate={end.Value:yyyy-MM-dd}");
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (assigneeId.HasValue) query.Add($"assigneeUserId={assigneeId.Value}");

            var qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<ScheduleEventDto>>>($"/api/v1/assessment-schedules/planner{qs}", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<ScheduleEventDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch planner schedule from EduScope API");
            return Array.Empty<ScheduleEventDto>();
        }
    }

    public async Task<IReadOnlyList<AssessmentInstanceDto>> GetAssessmentsAsync(string? status = null, Guid? branchId = null, Guid? evaluatorUserId = null, string? targetType = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (!string.IsNullOrEmpty(status)) query.Add($"status={Uri.EscapeDataString(status)}");
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (evaluatorUserId.HasValue) query.Add($"evaluatorUserId={evaluatorUserId.Value}");
            if (!string.IsNullOrEmpty(targetType)) query.Add($"targetType={Uri.EscapeDataString(targetType)}");

            var qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<AssessmentInstanceDto>>>($"/api/v1/assessments{qs}", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<AssessmentInstanceDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assessments from EduScope API");
            return Array.Empty<AssessmentInstanceDto>();
        }
    }

    public async Task<AssessmentInstanceDto?> GetAssessmentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/assessments/{id}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;

            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>(cancellationToken: cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch assessment '{Id}' from EduScope API", id);
            return null;
        }
    }

    public async Task<ApiResponse<AssessmentInstanceDto>?> SaveAssessmentDraftAsync(Guid id, SaveAssessmentDraftRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/assessments/{id}/draft", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save assessment draft");
            return ApiResponse<AssessmentInstanceDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssessmentInstanceDto>?> SubmitAssessmentAsync(Guid id, SubmitAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessments/{id}/submit", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit assessment");
            return ApiResponse<AssessmentInstanceDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<int>?> BatchSaveDraftAsync(BatchSaveDraftRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessments/batch-draft", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<int>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to batch save drafts");
            return ApiResponse<int>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<int>?> BatchSubmitAsync(BatchSubmitRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/assessments/batch-submit", request, cancellationToken);
            return await response.Content.ReadFromJsonAsync<ApiResponse<int>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to batch submit assessments");
            return ApiResponse<int>.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (filter?.BranchId.HasValue == true) query.Add($"BranchId={filter.BranchId.Value}");
            if (filter?.AcademicSessionId.HasValue == true) query.Add($"AcademicSessionId={filter.AcademicSessionId.Value}");
            if (!string.IsNullOrEmpty(filter?.TargetType)) query.Add($"TargetType={Uri.EscapeDataString(filter.TargetType)}");
            if (!string.IsNullOrEmpty(filter?.Status)) query.Add($"Status={Uri.EscapeDataString(filter.Status)}");

            var qs = query.Count > 0 ? "?" + string.Join("&", query) : string.Empty;
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<PendingReviewDto>>>($"/api/v1/assessment-reviews/pending{qs}", cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<PendingReviewDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch pending reviews from EduScope API");
            return Array.Empty<PendingReviewDto>();
        }
    }

    public async Task<ApiResponse<ReviewDetailDto>?> GetReviewDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/assessment-reviews/{id}", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<ReviewDetailDto>.Fail(response.StatusCode == System.Net.HttpStatusCode.Forbidden
                    ? "Unauthorized: Supervisory access required."
                    : $"Request failed with status {(int)response.StatusCode}.");
            }
            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<ReviewDetailDto>>(cancellationToken: cancellationToken);
            if (payload != null)
                return payload;

            return ApiResponse<ReviewDetailDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch review detail '{Id}' from EduScope API", id);
            return ApiResponse<ReviewDetailDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssessmentInstanceDto>?> ApproveAssessmentAsync(Guid id, ApproveAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-reviews/{id}/approve", request, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<AssessmentInstanceDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to approve assessment");
            return ApiResponse<AssessmentInstanceDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<AssessmentInstanceDto>?> ReturnAssessmentAsync(Guid id, ReturnAssessmentRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/assessment-reviews/{id}/return", request, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<AssessmentInstanceDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<AssessmentInstanceDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to return assessment");
            return ApiResponse<AssessmentInstanceDto>.Fail(ex.Message);
        }
    }

    public async Task<DashboardSummaryDto?> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<DashboardSummaryDto>>("/api/v1/dashboard/summary", cancellationToken);
            return response?.Success == true ? response.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get dashboard summary from API");
            return null;
        }
    }

    public async Task<DashboardAnalyticsApiResult> GetDashboardAnalyticsAsync(
        DashboardAnalyticsFilterRequest? filter = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildDashboardAnalyticsQueryUrl("/api/v1/dashboard/analytics", filter);
            var response = await _httpClient.GetAsync(url, cancellationToken);
            ApiResponse<DashboardAnalyticsDto>? body = null;
            if (response.Content.Headers.ContentLength != 0)
            {
                try
                {
                    body = await response.Content.ReadFromJsonAsync<ApiResponse<DashboardAnalyticsDto>>(cancellationToken: cancellationToken);
                }
                catch
                {
                    // ignore non-JSON body
                }
            }

            if (response.IsSuccessStatusCode && body?.Success == true && body.Data != null)
            {
                return new DashboardAnalyticsApiResult
                {
                    Success = true,
                    StatusCode = (int)response.StatusCode,
                    Data = body.Data
                };
            }

            return new DashboardAnalyticsApiResult
            {
                Success = false,
                StatusCode = (int)response.StatusCode,
                ErrorMessage = body?.Message ?? $"Unable to load dashboard analytics (status {(int)response.StatusCode})."
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch dashboard analytics from API");
            return new DashboardAnalyticsApiResult
            {
                Success = false,
                StatusCode = 500,
                ErrorMessage = "Unable to load analytics data right now."
            };
        }
    }

    private static string BuildDashboardAnalyticsQueryUrl(string basePath, DashboardAnalyticsFilterRequest? filter)
    {
        if (filter == null) return basePath;
        var q = new List<string>();
        if (filter.DateFrom.HasValue) q.Add($"dateFrom={filter.DateFrom.Value:yyyy-MM-dd}");
        if (filter.DateTo.HasValue) q.Add($"dateTo={filter.DateTo.Value:yyyy-MM-dd}");
        if (filter.AcademicSessionId.HasValue) q.Add($"academicSessionId={filter.AcademicSessionId.Value}");
        if (filter.SchoolId.HasValue) q.Add($"schoolId={filter.SchoolId.Value}");
        if (filter.BranchId.HasValue) q.Add($"branchId={filter.BranchId.Value}");
        if (filter.GradeClassId.HasValue) q.Add($"gradeClassId={filter.GradeClassId.Value}");
        if (filter.ClassSectionId.HasValue) q.Add($"classSectionId={filter.ClassSectionId.Value}");
        if (filter.SubjectId.HasValue) q.Add($"subjectId={filter.SubjectId.Value}");
        if (filter.CoordinatorId.HasValue) q.Add($"coordinatorId={filter.CoordinatorId.Value}");
        if (filter.TeacherId.HasValue) q.Add($"teacherId={filter.TeacherId.Value}");
        if (!string.IsNullOrWhiteSpace(filter.Granularity)) q.Add($"granularity={Uri.EscapeDataString(filter.Granularity)}");
        return q.Count > 0 ? $"{basePath}?{string.Join("&", q)}" : basePath;
    }

    public async Task<IReadOnlyList<ObservationSummaryDto>> GetObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildObservationQueryUrl("/api/v1/observations", filter);
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<ObservationSummaryDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<ObservationSummaryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch observations from API");
            return Array.Empty<ObservationSummaryDto>();
        }
    }

    public async Task<IReadOnlyList<ObservationSummaryDto>> GetAwaitingReleaseObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildObservationQueryUrl("/api/v1/observations/awaiting-release", filter);
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<ObservationSummaryDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<ObservationSummaryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch awaiting-release observations from API");
            return Array.Empty<ObservationSummaryDto>();
        }
    }

    public async Task<IReadOnlyList<ObservationSummaryDto>> GetSupervisoryObservationsAsync(ObservationFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildObservationQueryUrl("/api/v1/observations/supervisory", filter);
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<IReadOnlyList<ObservationSummaryDto>>>(url, cancellationToken);
            return response?.Success == true && response.Data != null ? response.Data : Array.Empty<ObservationSummaryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch supervisory observations from API");
            return Array.Empty<ObservationSummaryDto>();
        }
    }

    public async Task<ApiResponse<ObservationDetailDto>?> GetObservationDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/observations/{id}", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<ObservationDetailDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<ObservationDetailDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch observation detail '{Id}'", id);
            return ApiResponse<ObservationDetailDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<ObservationSummaryDto>?> ReleaseObservationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/observations/{id}/release", null, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<ObservationSummaryDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<ObservationSummaryDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to release observation '{Id}'", id);
            return ApiResponse<ObservationSummaryDto>.Fail(ex.Message);
        }
    }

    public async Task<ApiResponse<ObservationDetailDto>?> AcknowledgeObservationAsync(Guid id, AcknowledgeObservationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/observations/{id}/acknowledge", request, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<ObservationDetailDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<ObservationDetailDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to acknowledge observation '{Id}'", id);
            return ApiResponse<ObservationDetailDto>.Fail(ex.Message);
        }
    }

    private static string BuildObservationQueryUrl(string basePath, ObservationFilter? filter)
    {
        if (filter == null) return basePath;
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(filter.Status)) query.Add($"status={Uri.EscapeDataString(filter.Status)}");
        if (filter.BranchId.HasValue) query.Add($"branchId={filter.BranchId.Value}");
        if (!string.IsNullOrWhiteSpace(filter.Search)) query.Add($"search={Uri.EscapeDataString(filter.Search)}");
        return query.Count > 0 ? $"{basePath}?{string.Join("&", query)}" : basePath;
    }

    #endregion

    #region Phase 6.3 Corrective Actions Tracker

    public async Task<CorrectiveActionBoardDto?> GetCorrectiveActionsBoardAsync(CorrectiveActionFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildCorrectiveActionQueryUrl("/api/v1/corrective-actions", filter);
            var result = await _httpClient.GetFromJsonAsync<ApiResponse<CorrectiveActionBoardDto>>(url, cancellationToken);
            return result?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch corrective actions board.");
            return null;
        }
    }

    public async Task<IReadOnlyList<CorrectiveActionSummaryDto>> GetMyCorrectiveActionsAsync(CorrectiveActionFilter? filter = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = BuildCorrectiveActionQueryUrl("/api/v1/corrective-actions/my", filter);
            var result = await _httpClient.GetFromJsonAsync<ApiResponse<List<CorrectiveActionSummaryDto>>>(url, cancellationToken);
            return result?.Data ?? new List<CorrectiveActionSummaryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch my corrective actions.");
            return Array.Empty<CorrectiveActionSummaryDto>();
        }
    }

    public async Task<IReadOnlyList<CorrectiveActionSummaryDto>> GetCorrectiveActionsByAssessmentAsync(Guid assessmentInstanceId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _httpClient.GetFromJsonAsync<ApiResponse<List<CorrectiveActionSummaryDto>>>(
                $"/api/v1/corrective-actions/by-assessment/{assessmentInstanceId}", cancellationToken);
            return result?.Data ?? new List<CorrectiveActionSummaryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch corrective actions for assessment '{AssessmentInstanceId}'", assessmentInstanceId);
            return Array.Empty<CorrectiveActionSummaryDto>();
        }
    }

    public async Task<IReadOnlyList<CorrectiveActionAssigneeOptionDto>> GetEligibleCorrectiveActionAssigneesAsync(Guid? branchId = null, Guid? assessmentInstanceId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>();
            if (branchId.HasValue) query.Add($"branchId={branchId.Value}");
            if (assessmentInstanceId.HasValue) query.Add($"assessmentInstanceId={assessmentInstanceId.Value}");
            var url = query.Count > 0
                ? $"/api/v1/corrective-actions/eligible-assignees?{string.Join("&", query)}"
                : "/api/v1/corrective-actions/eligible-assignees";
            var result = await _httpClient.GetFromJsonAsync<ApiResponse<List<CorrectiveActionAssigneeOptionDto>>>(url, cancellationToken);
            return result?.Data ?? new List<CorrectiveActionAssigneeOptionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch eligible corrective action assignees.");
            return Array.Empty<CorrectiveActionAssigneeOptionDto>();
        }
    }

    public async Task<ApiResponse<CorrectiveActionDetailDto>?> GetCorrectiveActionDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/corrective-actions/{id}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (response.Content.Headers.ContentLength > 0)
                {
                    var err = await response.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>(cancellationToken: cancellationToken);
                    if (err != null) return err;
                }
                return ApiResponse<CorrectiveActionDetailDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch corrective action detail '{Id}'", id);
            return ApiResponse<CorrectiveActionDetailDto>.Fail(ex.Message);
        }
    }

    public Task<ApiResponse<CorrectiveActionDetailDto>?> CreateCorrectiveActionAsync(CreateCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync("/api/v1/corrective-actions", request, cancellationToken);

    public async Task<ApiResponse<CorrectiveActionDetailDto>?> UpdateCorrectiveActionAsync(Guid id, UpdateCorrectiveActionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/v1/corrective-actions/{id}", request, cancellationToken);
            return await ReadCorrectiveActionResponseAsync(response, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update corrective action '{Id}'", id);
            return ApiResponse<CorrectiveActionDetailDto>.Fail(ex.Message);
        }
    }

    public Task<ApiResponse<CorrectiveActionDetailDto>?> AssignCorrectiveActionAsync(Guid id, AssignCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/assign", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> StartCorrectiveActionAsync(Guid id, CancellationToken cancellationToken = default)
        => PostCorrectiveActionEmptyAsync($"/api/v1/corrective-actions/{id}/start", cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> AddCorrectiveActionUpdateAsync(Guid id, AddCorrectiveActionUpdateRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/updates", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> SubmitCorrectiveActionAsync(Guid id, SubmitCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/submit", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> VerifyCorrectiveActionAsync(Guid id, VerifyCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/verify", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> ReturnCorrectiveActionAsync(Guid id, ReturnCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/return", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> ReopenCorrectiveActionAsync(Guid id, ReopenCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/reopen", request, cancellationToken);

    public Task<ApiResponse<CorrectiveActionDetailDto>?> CancelCorrectiveActionAsync(Guid id, CancelCorrectiveActionRequest request, CancellationToken cancellationToken = default)
        => PostCorrectiveActionJsonAsync($"/api/v1/corrective-actions/{id}/cancel", request, cancellationToken);

    public async Task<ApiResponse<FileUploadResponseDto>?> UploadAttachmentAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new MultipartFormDataContent();
            using var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
            content.Add(streamContent, "file", fileName);

            var response = await _httpClient.PostAsync("/api/v1/attachments/upload", content, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<FileUploadResponseDto>.Fail($"Upload failed with status {(int)response.StatusCode}.");
            }
            var parsed = await response.Content.ReadFromJsonAsync<ApiResponse<FileUploadResponseDto>>(cancellationToken: cancellationToken);
            if (parsed != null)
                return parsed;

            return ApiResponse<FileUploadResponseDto>.Fail($"Upload failed with status {(int)response.StatusCode}.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upload attachment '{FileName}'", fileName);
            return ApiResponse<FileUploadResponseDto>.Fail(ex.Message);
        }
    }

    public async Task<(byte[] bytes, string contentType, string fileName)?> DownloadAttachmentAsync(
        Guid fileId,
        bool inline = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var url = inline
                ? $"/api/v1/attachments/{fileId}?inline=true"
                : $"/api/v1/attachments/{fileId}";
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? "evidence";
            return (bytes, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to download attachment '{FileId}'", fileId);
            return null;
        }
    }

    public async Task<ApiResponse<object>?> DeleteAttachmentAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/v1/attachments/{fileId}", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return response.IsSuccessStatusCode
                    ? ApiResponse<object>.Ok(new { fileId }, "Evidence file removed.")
                    : ApiResponse<object>.Fail($"Delete failed with status {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<ApiResponse<object>>(cancellationToken: cancellationToken)
                   ?? ApiResponse<object>.Fail($"Delete failed with status {(int)response.StatusCode}.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete attachment '{FileId}'", fileId);
            return ApiResponse<object>.Fail(ex.Message);
        }
    }

    public async Task<(byte[] bytes, string contentType, string fileName)?> DownloadCorrectiveActionEvidenceAsync(
        Guid correctiveActionId,
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/corrective-actions/{correctiveActionId}/evidence/{fileId}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? "evidence";
            return (bytes, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to download evidence '{FileId}' for action '{ActionId}'", fileId, correctiveActionId);
            return null;
        }
    }

    private async Task<ApiResponse<CorrectiveActionDetailDto>?> PostCorrectiveActionJsonAsync<TReq>(
        string url,
        TReq request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(url, request, cancellationToken);
            return await ReadCorrectiveActionResponseAsync(response, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "POST request failed for '{Url}'", url);
            return ApiResponse<CorrectiveActionDetailDto>.Fail(ex.Message);
        }
    }

    private async Task<ApiResponse<CorrectiveActionDetailDto>?> PostCorrectiveActionEmptyAsync(
        string url,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsync(url, null, cancellationToken);
            return await ReadCorrectiveActionResponseAsync(response, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "POST request failed for '{Url}'", url);
            return ApiResponse<CorrectiveActionDetailDto>.Fail(ex.Message);
        }
    }

    private static async Task<ApiResponse<CorrectiveActionDetailDto>?> ReadCorrectiveActionResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength == 0)
        {
            return ApiResponse<CorrectiveActionDetailDto>.Fail($"Request failed with status {(int)response.StatusCode}.");
        }
        return await response.Content.ReadFromJsonAsync<ApiResponse<CorrectiveActionDetailDto>>(cancellationToken: cancellationToken);
    }

    private static string BuildCorrectiveActionQueryUrl(string basePath, CorrectiveActionFilter? filter)
    {
        if (filter == null) return basePath;
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(filter.Status)) query.Add($"status={Uri.EscapeDataString(filter.Status)}");
        if (!string.IsNullOrWhiteSpace(filter.Priority)) query.Add($"priority={Uri.EscapeDataString(filter.Priority)}");
        if (filter.BranchId.HasValue) query.Add($"branchId={filter.BranchId.Value}");
        if (filter.AssignedToUserId.HasValue) query.Add($"assignedToUserId={filter.AssignedToUserId.Value}");
        if (filter.AssessmentInstanceId.HasValue) query.Add($"assessmentInstanceId={filter.AssessmentInstanceId.Value}");
        if (!string.IsNullOrWhiteSpace(filter.Search)) query.Add($"search={Uri.EscapeDataString(filter.Search)}");
        if (!string.IsNullOrWhiteSpace(filter.SortBy)) query.Add($"sortBy={Uri.EscapeDataString(filter.SortBy)}");
        return query.Count > 0 ? $"{basePath}?{string.Join("&", query)}" : basePath;
    }

    #endregion

    #region Phase 7.1 Reporting Engine & Aggregations

    public async Task<ApiResponse<ReportFilterMetadataDto>?> GetReportFilterMetadataAsync(CancellationToken cancellationToken = default)
        => await GetReportApiAsync<ReportFilterMetadataDto>("/api/v1/reports/metadata", cancellationToken);

    public async Task<ApiResponse<SchoolAssessmentSummaryReportDto>?> GetAssessmentSummaryReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<SchoolAssessmentSummaryReportDto>(BuildReportQueryUrl("/api/v1/reports/assessment-summary", filter), cancellationToken);

    public async Task<ApiResponse<CoordinatorWorkloadReportDto>?> GetCoordinatorWorkloadReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<CoordinatorWorkloadReportDto>(BuildReportQueryUrl("/api/v1/reports/coordinator-workload", filter), cancellationToken);

    public async Task<ApiResponse<TeacherObservationReportDto>?> GetTeacherObservationReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<TeacherObservationReportDto>(BuildReportQueryUrl("/api/v1/reports/teacher-observations", filter), cancellationToken);

    public async Task<ApiResponse<StudentAssessmentReportDto>?> GetStudentAssessmentReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<StudentAssessmentReportDto>(BuildReportQueryUrl("/api/v1/reports/student-assessments", filter), cancellationToken);

    public async Task<ApiResponse<CorrectiveActionReportDto>?> GetCorrectiveActionReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<CorrectiveActionReportDto>(BuildReportQueryUrl("/api/v1/reports/corrective-actions", filter), cancellationToken);

    public async Task<ApiResponse<SchoolComparisonReportDto>?> GetSchoolComparisonReportAsync(ReportFilterRequest filter, CancellationToken cancellationToken = default)
        => await GetReportApiAsync<SchoolComparisonReportDto>(BuildReportQueryUrl("/api/v1/reports/school-comparison", filter), cancellationToken);

    public async Task<ReportExportApiResponse> ExportReportAsync(string reportKey, string format, ReportFilterRequest filter, CancellationToken cancellationToken = default)
    {
        var safeFormat = (format ?? string.Empty).Trim().ToLowerInvariant();
        if (safeFormat != "docx" && safeFormat != "pdf" && safeFormat != "csv")
        {
            return new ReportExportApiResponse
            {
                Success = false,
                StatusCode = 400,
                ErrorMessage = $"Unsupported export format '{format}'."
            };
        }

        try
        {
            var baseUrl = BuildReportQueryUrl($"/api/v1/reports/export/{safeFormat}", filter);
            var separator = baseUrl.Contains('?') ? "&" : "?";
            var url = $"{baseUrl}{separator}report={Uri.EscapeDataString(reportKey ?? string.Empty)}";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                string? msg = null;
                try
                {
                    var err = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(cancellationToken: cancellationToken);
                    msg = err?.Message;
                }
                catch
                {
                    // ignore non-JSON body
                }

                return new ReportExportApiResponse
                {
                    Success = false,
                    StatusCode = (int)response.StatusCode,
                    ErrorMessage = msg ?? $"Export failed with status {(int)response.StatusCode}."
                };
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                           ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                           ?? $"EduScope_Report.{safeFormat}";

            return new ReportExportApiResponse
            {
                Success = true,
                StatusCode = (int)response.StatusCode,
                Content = bytes,
                ContentType = contentType,
                FileName = fileName
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to export report '{ReportKey}' as '{Format}'", reportKey, format);
            return new ReportExportApiResponse
            {
                Success = false,
                StatusCode = 500,
                ErrorMessage = "Unable to export report right now. Please try again."
            };
        }
    }

    private async Task<ApiResponse<T>?> GetReportApiAsync<T>(string url, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
            {
                return ApiResponse<T>.Fail($"Request failed with status {(int)response.StatusCode}.");
            }
            return await response.Content.ReadFromJsonAsync<ApiResponse<T>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch report endpoint '{Url}'", url);
            return ApiResponse<T>.Fail("Unable to load report data right now.");
        }
    }

    private static string BuildReportQueryUrl(string basePath, ReportFilterRequest? filter)
    {
        if (filter == null) return basePath;
        var q = new List<string>();
        if (filter.DateFrom.HasValue) q.Add($"dateFrom={filter.DateFrom.Value:yyyy-MM-dd}");
        if (filter.DateTo.HasValue) q.Add($"dateTo={filter.DateTo.Value:yyyy-MM-dd}");
        if (filter.AcademicSessionId.HasValue) q.Add($"academicSessionId={filter.AcademicSessionId.Value}");
        if (filter.SchoolId.HasValue) q.Add($"schoolId={filter.SchoolId.Value}");
        if (filter.BranchId.HasValue) q.Add($"branchId={filter.BranchId.Value}");
        if (filter.GradeClassId.HasValue) q.Add($"gradeClassId={filter.GradeClassId.Value}");
        if (filter.ClassSectionId.HasValue) q.Add($"classSectionId={filter.ClassSectionId.Value}");
        if (filter.SubjectId.HasValue) q.Add($"subjectId={filter.SubjectId.Value}");
        if (!string.IsNullOrWhiteSpace(filter.TargetType)) q.Add($"targetType={Uri.EscapeDataString(filter.TargetType)}");
        if (!string.IsNullOrWhiteSpace(filter.Status)) q.Add($"status={Uri.EscapeDataString(filter.Status)}");
        if (filter.CoordinatorId.HasValue) q.Add($"coordinatorId={filter.CoordinatorId.Value}");
        if (filter.TeacherId.HasValue) q.Add($"teacherId={filter.TeacherId.Value}");
        if (filter.AssignedToUserId.HasValue) q.Add($"assignedToUserId={filter.AssignedToUserId.Value}");
        if (!string.IsNullOrWhiteSpace(filter.Priority)) q.Add($"priority={Uri.EscapeDataString(filter.Priority)}");
        if (!string.IsNullOrWhiteSpace(filter.Search)) q.Add($"search={Uri.EscapeDataString(filter.Search)}");
        if (!string.IsNullOrWhiteSpace(filter.SortBy)) q.Add($"sortBy={Uri.EscapeDataString(filter.SortBy)}");
        if (!string.IsNullOrWhiteSpace(filter.SortDir)) q.Add($"sortDir={Uri.EscapeDataString(filter.SortDir)}");
        q.Add($"pageNumber={Math.Max(1, filter.PageNumber)}");
        q.Add($"pageSize={Math.Clamp(filter.PageSize <= 0 ? 25 : filter.PageSize, 1, 100)}");
        return $"{basePath}?{string.Join("&", q)}";
    }

    #endregion

    #region Phase 8.1 Notifications & Alert Dispatcher

    public async Task<ApiResponse<NotificationSummaryDto>?> GetNotificationSummaryAsync(int take = 8, CancellationToken cancellationToken = default)
    {
        return await GetReportApiAsync<NotificationSummaryDto>($"/api/v1/notifications/summary?take={Math.Clamp(take, 1, 20)}", cancellationToken);
    }

    public async Task<ApiResponse<int>?> GetNotificationUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        return await GetReportApiAsync<int>("/api/v1/notifications/unread-count", cancellationToken);
    }

    public async Task<ApiResponse<NotificationListResponse>?> GetNotificationsAsync(string filter = "all", int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var safeFilter = Uri.EscapeDataString(string.IsNullOrWhiteSpace(filter) ? "all" : filter);
        return await GetReportApiAsync<NotificationListResponse>($"/api/v1/notifications?filter={safeFilter}&page={Math.Max(1, page)}&pageSize={Math.Clamp(pageSize, 1, 50)}", cancellationToken);
    }

    public async Task<ApiResponse<MarkNotificationReadResponse>?> MarkNotificationAsReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync($"/api/v1/notifications/{id}/read", null, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<MarkNotificationReadResponse>.Fail($"Request failed with status {(int)response.StatusCode}.");
            return await response.Content.ReadFromJsonAsync<ApiResponse<MarkNotificationReadResponse>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to mark notification {NotificationId} as read", id);
            return ApiResponse<MarkNotificationReadResponse>.Fail("Unable to update notification.");
        }
    }

    public async Task<ApiResponse<MarkAllNotificationsReadResponse>?> MarkAllNotificationsAsReadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsync("/api/v1/notifications/read-all", null, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<MarkAllNotificationsReadResponse>.Fail($"Request failed with status {(int)response.StatusCode}.");
            return await response.Content.ReadFromJsonAsync<ApiResponse<MarkAllNotificationsReadResponse>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to mark all notifications as read");
            return ApiResponse<MarkAllNotificationsReadResponse>.Fail("Unable to update notifications.");
        }
    }

    public async Task<NotificationOpenApiResult> ResolveNotificationOpenAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/notifications/{id}/open", cancellationToken);
            var payload = response.Content.Headers.ContentLength == 0
                ? null
                : await response.Content.ReadFromJsonAsync<ApiResponse<NotificationOpenResolutionDto>>(cancellationToken: cancellationToken);

            return new NotificationOpenApiResult
            {
                StatusCode = (int)response.StatusCode,
                Data = payload?.Data
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to resolve notification open destination {NotificationId}", id);
            return new NotificationOpenApiResult { StatusCode = 500 };
        }
    }

    #endregion

    #region Phase 8.4 Audit Trail & Support Access

    public async Task<ApiResponse<AuditLogPageResponse>?> GetAuditLogsAsync(AuditFilterRequest filter, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = new List<string>
            {
                $"page={Math.Max(1, filter.Page)}",
                $"pageSize={Math.Clamp(filter.PageSize, 10, 100)}"
            };
            if (filter.DateFrom.HasValue) query.Add($"dateFrom={filter.DateFrom.Value:yyyy-MM-dd}");
            if (filter.DateTo.HasValue) query.Add($"dateTo={filter.DateTo.Value:yyyy-MM-dd}");
            if (filter.SchoolId.HasValue) query.Add($"schoolId={filter.SchoolId.Value}");
            if (filter.BranchId.HasValue) query.Add($"branchId={filter.BranchId.Value}");
            if (filter.UserId.HasValue) query.Add($"userId={filter.UserId.Value}");
            if (!string.IsNullOrWhiteSpace(filter.Category)) query.Add($"category={Uri.EscapeDataString(filter.Category)}");
            if (!string.IsNullOrWhiteSpace(filter.EntityType)) query.Add($"entityType={Uri.EscapeDataString(filter.EntityType)}");
            if (!string.IsNullOrWhiteSpace(filter.EntityId)) query.Add($"entityId={Uri.EscapeDataString(filter.EntityId)}");
            if (!string.IsNullOrWhiteSpace(filter.Search)) query.Add($"search={Uri.EscapeDataString(filter.Search)}");

            var response = await _httpClient.GetAsync($"/api/v1/audit?{string.Join("&", query)}", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<AuditLogPageResponse>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<AuditLogPageResponse>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query audit logs");
            return ApiResponse<AuditLogPageResponse>.Fail("Unable to load audit history right now.");
        }
    }

    public async Task<ApiResponse<AuditFilterOptionsDto>?> GetAuditFilterOptionsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/v1/audit/filters", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<AuditFilterOptionsDto>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<AuditFilterOptionsDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load audit filter options");
            return ApiResponse<AuditFilterOptionsDto>.Fail("Unable to load audit filter options.");
        }
    }

    public async Task<ApiResponse<SupportSessionDto>?> StartSupportSessionAsync(StartSupportSessionRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/v1/support-access/sessions", request, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SupportSessionDto>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to start support session");
            return ApiResponse<SupportSessionDto>.Fail("Unable to start support session.");
        }
    }

    public async Task<ApiResponse<SupportSessionDto>?> EndSupportSessionAsync(Guid sessionId, EndSupportSessionRequest? request = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"/api/v1/support-access/sessions/{sessionId}/end", request ?? new EndSupportSessionRequest(), cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SupportSessionDto>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to end support session {SessionId}", sessionId);
            return ApiResponse<SupportSessionDto>.Fail("Unable to end support session.");
        }
    }

    public async Task<ApiResponse<SupportSessionDto?>?> GetActiveSupportSessionAsync(Guid? sessionId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = sessionId.HasValue
                ? $"/api/v1/support-access/sessions/active?sessionId={sessionId.Value}"
                : "/api/v1/support-access/sessions/active";
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<SupportSessionDto?>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<SupportSessionDto?>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check active support session");
            return ApiResponse<SupportSessionDto?>.Fail("Unable to verify support session.");
        }
    }

    public async Task<ApiResponse<IReadOnlyList<SupportSessionDto>>?> GetRecentSupportSessionsAsync(int take = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/v1/support-access/sessions?take={take}", cancellationToken);
            if (response.Content.Headers.ContentLength == 0)
                return ApiResponse<IReadOnlyList<SupportSessionDto>>.Fail($"Request failed with status {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<ApiResponse<IReadOnlyList<SupportSessionDto>>>(cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load recent support sessions");
            return ApiResponse<IReadOnlyList<SupportSessionDto>>.Fail("Unable to load support sessions.");
        }
    }

    #endregion

}
