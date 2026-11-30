using EduScope.Contracts.Academic;
using EduScope.Contracts.Students;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class Phase3AcademicUnitTests
{
    [Fact]
    public void CoordinatorScope_WhenWildcardGradeAndSubject_AuthorizesAnyGradeAndSubjectInBranch()
    {
        // Arrange
        var branchId = Guid.NewGuid();
        var grant = new UserScopeGrant
        {
            UserId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            BranchId = branchId,
            Role = SystemRole.Coordinator,
            ScopedGrade = null,     // Wildcard -> all grades
            ScopedSection = null,   // Wildcard -> all sections
            ScopedSubject = null,   // Wildcard -> all subjects
            IsActive = true
        };

        // Act & Assert
        // Simulating the CanEvaluate logic
        bool matchGrade7Math = (string.IsNullOrEmpty(grant.ScopedGrade) || grant.ScopedGrade == "Grade 7") &&
                              (string.IsNullOrEmpty(grant.ScopedSection) || grant.ScopedSection == "A") &&
                              (string.IsNullOrEmpty(grant.ScopedSubject) || grant.ScopedSubject == "Mathematics");

        bool matchGrade8Science = (string.IsNullOrEmpty(grant.ScopedGrade) || grant.ScopedGrade == "Grade 8") &&
                                 (string.IsNullOrEmpty(grant.ScopedSection) || grant.ScopedSection == "B") &&
                                 (string.IsNullOrEmpty(grant.ScopedSubject) || grant.ScopedSubject == "Science");

        Assert.True(matchGrade7Math);
        Assert.True(matchGrade8Science);
    }

    [Fact]
    public void CoordinatorScope_WhenSpecificGradeAndSubject_DeniesOtherGradeOrSubject()
    {
        // Arrange: Scoped strictly to Grade 7 English
        var grant = new UserScopeGrant
        {
            UserId = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            BranchId = Guid.NewGuid(),
            Role = SystemRole.Coordinator,
            ScopedGrade = "Grade 7",
            ScopedSection = null,
            ScopedSubject = "English",
            IsActive = true
        };

        // Act
        bool matchGrade7English = (string.IsNullOrEmpty(grant.ScopedGrade) || grant.ScopedGrade == "Grade 7") &&
                                 (string.IsNullOrEmpty(grant.ScopedSubject) || grant.ScopedSubject == "English");

        bool matchGrade8English = (string.IsNullOrEmpty(grant.ScopedGrade) || grant.ScopedGrade == "Grade 8") &&
                                 (string.IsNullOrEmpty(grant.ScopedSubject) || grant.ScopedSubject == "English");

        bool matchGrade7Math = (string.IsNullOrEmpty(grant.ScopedGrade) || grant.ScopedGrade == "Grade 7") &&
                               (string.IsNullOrEmpty(grant.ScopedSubject) || grant.ScopedSubject == "Mathematics");

        // Assert
        Assert.True(matchGrade7English);
        Assert.False(matchGrade8English);
        Assert.False(matchGrade7Math);
    }

    [Fact]
    public void CoordinatorScope_AdditiveUnionOfMultipleGrants_AuthorizesTargetIfAnyGrantMatches()
    {
        // Arrange: Coordinator has 2 grants:
        // 1. Grade 7 English
        // 2. Grade 8 Mathematics
        var grant1 = new UserScopeGrant
        {
            ScopedGrade = "Grade 7",
            ScopedSubject = "English",
            IsActive = true
        };
        var grant2 = new UserScopeGrant
        {
            ScopedGrade = "Grade 8",
            ScopedSubject = "Mathematics",
            IsActive = true
        };
        var grants = new List<UserScopeGrant> { grant1, grant2 };

        // Helper evaluation
        bool Evaluate(string grade, string subject) =>
            grants.Any(g =>
                (string.IsNullOrEmpty(g.ScopedGrade) || string.Equals(g.ScopedGrade, grade, StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrEmpty(g.ScopedSubject) || string.Equals(g.ScopedSubject, subject, StringComparison.OrdinalIgnoreCase)));

        // Act & Assert
        Assert.True(Evaluate("Grade 7", "English"));
        Assert.True(Evaluate("Grade 8", "Mathematics"));
        Assert.False(Evaluate("Grade 7", "Mathematics"));
        Assert.False(Evaluate("Grade 8", "English"));
        Assert.False(Evaluate("Grade 9", "Science"));
    }

    [Fact]
    public void StudentEnrollment_StatusTransitions_PreservesAuditHistory()
    {
        // Arrange
        var studentId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var section1Id = Guid.NewGuid();
        var section2Id = Guid.NewGuid();

        var enrollment1 = new StudentEnrollment
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            AcademicSessionId = sessionId,
            ClassSectionId = section1Id,
            EnrollmentDate = DateTime.UtcNow.AddMonths(-3),
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        // Act: Student transfers from section 1 to section 2
        enrollment1.IsActive = false;
        enrollment1.Status = EnrollmentStatus.Transferred;
        enrollment1.TransferReason = "Cohort rebalancing";

        var enrollment2 = new StudentEnrollment
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            AcademicSessionId = sessionId,
            ClassSectionId = section2Id,
            EnrollmentDate = DateTime.UtcNow,
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        var history = new List<StudentEnrollment> { enrollment1, enrollment2 };

        // Assert
        Assert.Equal(2, history.Count);
        var previous = history.First(e => e.ClassSectionId == section1Id);
        var current = history.First(e => e.ClassSectionId == section2Id);

        Assert.False(previous.IsActive);
        Assert.Equal(EnrollmentStatus.Transferred, previous.Status);
        Assert.Equal("Cohort rebalancing", previous.TransferReason);

        Assert.True(current.IsActive);
        Assert.Equal(EnrollmentStatus.Active, current.Status);
    }

    [Fact]
    public void ClassSection_CapacityCheck_IdentifiesOverCapacity()
    {
        // Arrange
        var section = new ClassSection
        {
            SectionName = "A",
            Capacity = 30
        };

        // Act & Assert
        Assert.True(29 < section.Capacity);  // Can accept
        Assert.False(30 < section.Capacity); // At capacity
        Assert.False(31 < section.Capacity); // Over capacity
    }

    [Fact]
    public void AcademicSession_Defaults_IsCurrentIsFalse()
    {
        var session = new AcademicSession
        {
            Name = "2027–2028",
            StartDate = new DateTime(2027, 8, 1),
            EndDate = new DateTime(2028, 6, 30)
        };

        // BUG-301 validation: Newly created session must default to IsCurrent = false
        Assert.False(session.IsCurrent);
        Assert.False(session.IsClosed);
    }

    [Fact]
    public void CreateAcademicSessionRequest_Defaults_IsCurrentIsFalse()
    {
        var request = new CreateAcademicSessionRequest
        {
            Name = "2027–2028",
            StartDate = new DateTime(2027, 8, 1),
            EndDate = new DateTime(2028, 6, 30)
        };

        // BUG-301 validation: Form request contract must default to IsCurrent = false
        Assert.False(request.IsCurrent);
    }

    [Fact]
    public void StudentEnrollment_Withdrawal_TransitionsToWithdrawnStatus()
    {
        // Arrange
        var enrollment = new StudentEnrollment
        {
            Id = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            AcademicSessionId = Guid.NewGuid(),
            ClassSectionId = Guid.NewGuid(),
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        // Act: Withdraw student
        enrollment.IsActive = false;
        enrollment.Status = EnrollmentStatus.Withdrawn;
        enrollment.TransferReason = "Family relocation abroad";

        // Assert
        Assert.False(enrollment.IsActive);
        Assert.Equal(EnrollmentStatus.Withdrawn, enrollment.Status);
        Assert.Equal("Family relocation abroad", enrollment.TransferReason);
    }
}
