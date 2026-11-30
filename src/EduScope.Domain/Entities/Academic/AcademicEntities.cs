using EduScope.Domain.Common;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Academic;

public class AcademicSession : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public string Name { get; set; } = string.Empty; // e.g. "2026–2027"
    public string? Code { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; } = false;
    public bool IsClosed { get; set; } = false;

    public ICollection<AcademicTerm> Terms { get; set; } = new List<AcademicTerm>();
}

public class AcademicTerm : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    public string Name { get; set; } = string.Empty; // e.g. "Term 1", "Midterm"
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal WeightagePercentage { get; set; } = 50.0m;
}

public class GradeClass : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public string Name { get; set; } = string.Empty; // e.g. "Grade 7"
    public string? Stage { get; set; } // e.g. "Primary", "Middle", "Secondary"
    public int DisplayOrder { get; set; }

    public ICollection<ClassSection> Sections { get; set; } = new List<ClassSection>();
}

public class ClassSection : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid GradeClassId { get; set; }
    public GradeClass? GradeClass { get; set; }

    public string SectionName { get; set; } = string.Empty; // e.g. "A"
    public string? RoomNumber { get; set; }
    public Guid? ClassTeacherUserId { get; set; }
    public int Capacity { get; set; } = 40;

    public ICollection<StudentEnrollment> Enrollments { get; set; } = new List<StudentEnrollment>();
}

public class SubjectMaster : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public string Code { get; set; } = string.Empty; // e.g. "ENG"
    public string Name { get; set; } = string.Empty; // e.g. "English"
    public string? Department { get; set; }
    public string? Description { get; set; }
}

public class TeacherSubjectMapping : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    public Guid TeacherUserId { get; set; }

    public Guid ClassSectionId { get; set; }
    public ClassSection? ClassSection { get; set; }

    public Guid SubjectId { get; set; }
    public SubjectMaster? Subject { get; set; }
}

public class Student : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public string RollNumber { get; set; } = string.Empty; // e.g. "07-014"
    public string FullName { get; set; } = string.Empty;
    public string? Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? GuardianName { get; set; }
    public string? GuardianPhone { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<StudentEnrollment> Enrollments { get; set; } = new List<StudentEnrollment>();
}

public class StudentEnrollment : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public Guid BranchId { get; set; }

    public Guid StudentId { get; set; }
    public Student? Student { get; set; }

    public Guid AcademicSessionId { get; set; }
    public AcademicSession? AcademicSession { get; set; }

    public Guid ClassSectionId { get; set; }
    public ClassSection? ClassSection { get; set; }

    public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public string? TransferReason { get; set; }
    public bool IsActive { get; set; } = true;
}
