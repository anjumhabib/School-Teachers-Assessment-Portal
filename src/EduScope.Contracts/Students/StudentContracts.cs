namespace EduScope.Contracts.Students;

public class StudentDto
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    public Guid? CurrentSessionId { get; set; }
    public string? CurrentSessionName { get; set; }
    public Guid? CurrentClassSectionId { get; set; }
    public string? CurrentGradeName { get; set; }
    public string? CurrentSectionName { get; set; }
    public string? CurrentSectionFullName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class CreateStudentRequest
{
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? Notes { get; set; }

    // Initial enrollment info
    public Guid AcademicSessionId { get; set; }
    public Guid ClassSectionId { get; set; }
}

public class UpdateStudentRequest
{
    public string RollNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
}

public class StudentEnrollmentDto
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string StudentFullName { get; set; } = string.Empty;
    public string StudentRollNumber { get; set; } = string.Empty;
    public Guid AcademicSessionId { get; set; }
    public string SessionName { get; set; } = string.Empty;
    public Guid ClassSectionId { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string FullSectionName { get; set; } = string.Empty;
    public DateTime EnrollmentDate { get; set; }
    public string Status { get; set; } = "Active";
    public string? TransferReason { get; set; }
    public bool IsActive { get; set; }
}

public class EnrollStudentRequest
{
    public Guid AcademicSessionId { get; set; }
    public Guid ClassSectionId { get; set; }
}

public class TransferSectionRequest
{
    public Guid TargetClassSectionId { get; set; }
    public string? Reason { get; set; }
}

public class WithdrawStudentRequest
{
    public string? Reason { get; set; }
    public DateTime? WithdrawalDate { get; set; }
}

public class ClassSectionRosterDto
{
    public Guid ClassSectionId { get; set; }
    public string GradeName { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int EnrolledCount { get; set; }
    public List<StudentEnrollmentDto> EnrolledStudents { get; set; } = new();
}
