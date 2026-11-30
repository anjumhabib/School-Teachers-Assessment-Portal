using EduScope.Contracts.Students;

namespace EduScope.Application.Interfaces;

public interface IStudentEnrollmentService
{
    Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? classSectionId = null, string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StudentDto> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default);
    Task<StudentDto> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default);
    Task<StudentEnrollmentDto> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default);
    Task<StudentEnrollmentDto> TransferSectionAsync(Guid studentId, Guid currentEnrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default);
    Task<StudentEnrollmentDto> WithdrawStudentAsync(Guid studentId, Guid currentEnrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default);
    Task<ClassSectionRosterDto> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default);
}
