using EduScope.Contracts.Academic;

namespace EduScope.Application.Interfaces;

public interface IAcademicStructureService
{
    // Academic Sessions
    Task<IReadOnlyList<AcademicSessionDto>> GetSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<AcademicSessionDto?> GetSessionByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AcademicSessionDto> CreateSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default);
    Task<AcademicSessionDto> UpdateSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default);
    Task<bool> SetCurrentSessionAsync(Guid id, CancellationToken cancellationToken = default);

    // Terms
    Task<IReadOnlyList<AcademicTermDto>> GetTermsAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<AcademicTermDto> CreateTermAsync(CreateAcademicTermRequest request, CancellationToken cancellationToken = default);

    // Grades
    Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<GradeClassDto> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default);

    // Sections
    Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<ClassSectionDto?> GetSectionByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ClassSectionDto> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default);

    // Subjects
    Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<SubjectDto?> GetSubjectByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SubjectDto> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default);

    // Teacher-Subject Mappings
    Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default);
    Task<TeacherSubjectMappingDto> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default);
    Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default);

    // Summary
    Task<AcademicStructureSummaryDto> GetSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default);
}
