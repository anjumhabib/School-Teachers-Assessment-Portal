using EduScope.Contracts.TeacherForms;

namespace EduScope.Application.Interfaces;

public interface ITeacherFormService
{
    Task<TeacherFormDto> AssignFormAsync(
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        AssignTeacherFormRequest request,
        string assignedByEmail,
        CancellationToken ct = default);

    Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(
        Guid tenantId,
        Guid? branchId = null,
        Guid? teacherUserId = null,
        string? status = null,
        CancellationToken ct = default);

    Task<TeacherFormDto?> GetTeacherFormByIdAsync(
        Guid id,
        Guid? requestingUserId = null,
        bool isSupervisor = false,
        CancellationToken ct = default);

    Task<TeacherFormDto> SaveDraftAsync(
        Guid formId,
        SaveTeacherFormDraftRequest request,
        Guid currentUserId,
        bool isSupervisor = false,
        CancellationToken ct = default);

    Task<TeacherFormDto> SubmitFormAsync(
        Guid formId,
        SubmitTeacherFormRequest request,
        Guid currentUserId,
        bool isSupervisor = false,
        CancellationToken ct = default);

    Task<TeacherFormDto> ReviewFormAsync(
        Guid formId,
        Guid reviewerUserId,
        string reviewerName,
        string? reviewRemarks,
        CancellationToken ct = default);
}
