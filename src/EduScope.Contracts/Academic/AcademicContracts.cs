namespace EduScope.Contracts.Academic;

public class AcademicSessionDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsClosed { get; set; }
    public int TermsCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreateAcademicSessionRequest
{
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; } = false;
}

public class UpdateAcademicSessionRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public bool IsClosed { get; set; }
}

public class AcademicTermDto
{
    public Guid Id { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal WeightagePercentage { get; set; }
}

public class CreateAcademicTermRequest
{
    public Guid AcademicSessionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal WeightagePercentage { get; set; } = 50.0m;
}

public class GradeClassDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Stage { get; set; }
    public int DisplayOrder { get; set; }
    public int SectionsCount { get; set; }
}

public class CreateGradeRequest
{
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Stage { get; set; }
    public int DisplayOrder { get; set; }
}

public class ClassSectionDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public Guid GradeClassId { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string GradeClassName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? RoomNumber { get; set; }
    public Guid? ClassTeacherUserId { get; set; }
    public string? ClassTeacherName { get; set; }
    public int Capacity { get; set; }
    public int EnrolledStudentsCount { get; set; }
}

public class CreateSectionRequest
{
    public Guid GradeClassId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public string? RoomNumber { get; set; }
    public int Capacity { get; set; } = 40;
    public Guid? ClassTeacherUserId { get; set; }
}

public class SubjectDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Description { get; set; }
}

public class CreateSubjectRequest
{
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Description { get; set; }
}

public class TeacherSubjectMappingDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public Guid AcademicSessionId { get; set; }
    public string SessionName { get; set; } = string.Empty;
    public Guid ClassSectionId { get; set; }
    public string SectionFullName { get; set; } = string.Empty;
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public string SubjectCode { get; set; } = string.Empty;
    public Guid TeacherUserId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public string TeacherEmail { get; set; } = string.Empty;
}

public class CreateTeacherSubjectMappingRequest
{
    public Guid AcademicSessionId { get; set; }
    public Guid ClassSectionId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid TeacherUserId { get; set; }
}

public class AcademicStructureSummaryDto
{
    public int TotalSessions { get; set; }
    public string CurrentSessionName { get; set; } = string.Empty;
    public int TotalGrades { get; set; }
    public int TotalSections { get; set; }
    public int TotalSubjects { get; set; }
    public int TotalOfferings { get; set; }
}
