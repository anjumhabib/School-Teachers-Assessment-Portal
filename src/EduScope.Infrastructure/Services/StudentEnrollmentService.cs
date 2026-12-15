using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Students;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class StudentEnrollmentService : IStudentEnrollmentService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFeatureEntitlementService _entitlementService;
    private readonly IAuditService _auditService;

    public StudentEnrollmentService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFeatureEntitlementService entitlementService,
        IAuditService auditService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _entitlementService = entitlementService;
        _auditService = auditService;
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId != Guid.Empty)
            return _tenantContext.TenantId;

        throw new UnauthorizedAccessException("Active tenant context is required.");
    }

    public async Task<IReadOnlyList<StudentDto>> GetStudentsAsync(Guid? branchId = null, Guid? classSectionId = null, string? searchTerm = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var query = _context.Students.IgnoreQueryFilters()
            .Include(s => s.Enrollments.Where(e => !e.IsDeleted))
                .ThenInclude(e => e.ClassSection)
                    .ThenInclude(cs => cs!.GradeClass)
            .Include(s => s.Enrollments.Where(e => !e.IsDeleted))
                .ThenInclude(e => e.AcademicSession)
            .Where(s => s.TenantId == tenantId && !s.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(s => s.BranchId == branchId.Value);
        }

        if (classSectionId.HasValue)
        {
            query = query.Where(s => s.Enrollments.Any(e => e.ClassSectionId == classSectionId.Value && e.IsActive && !e.IsDeleted));
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLower();
            query = query.Where(s => s.FullName.ToLower().Contains(term) || s.RollNumber.ToLower().Contains(term));
        }

        var students = await query
            .OrderBy(s => s.RollNumber)
            .ThenBy(s => s.FullName)
            .ToListAsync(cancellationToken);

        return students.Select(MapStudentToDto).ToList();
    }

    public async Task<StudentDto?> GetStudentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var s = await _context.Students.IgnoreQueryFilters()
            .Include(x => x.Enrollments.Where(e => !e.IsDeleted))
                .ThenInclude(e => e.ClassSection)
                    .ThenInclude(cs => cs!.GradeClass)
            .Include(x => x.Enrollments.Where(e => !e.IsDeleted))
                .ThenInclude(e => e.AcademicSession)
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, cancellationToken);

        if (s == null) return null;

        return MapStudentToDto(s);
    }

    public async Task<StudentDto> CreateStudentAsync(CreateStudentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        // 1. Quota Check for Enrolled Students
        await _entitlementService.EnsureWithinQuotaAsync(tenantId, LimitKey.MaxEnrolledStudents, 1, cancellationToken);

        // 2. Validate Target Section & Capacity
        var section = await _context.ClassSections.IgnoreQueryFilters()
            .Include(s => s.GradeClass)
            .Include(s => s.Enrollments.Where(e => e.IsActive && !e.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == request.ClassSectionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException($"Class section with ID {request.ClassSectionId} not found.");

        if (section.Enrollments.Count >= section.Capacity)
        {
            throw new InvalidOperationException($"Class section '{section.GradeClass?.Name} - {section.SectionName}' has reached maximum capacity ({section.Capacity} students).");
        }

        // 3. Validate Academic Session
        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.AcademicSessionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null)
            throw new KeyNotFoundException($"Academic session with ID {request.AcademicSessionId} not found.");

        // 4. Validate Roll Number uniqueness in branch
        var duplicateRoll = await _context.Students.IgnoreQueryFilters()
            .AnyAsync(s => s.TenantId == tenantId && s.BranchId == section.BranchId && s.RollNumber.ToLower() == request.RollNumber.Trim().ToLower() && !s.IsDeleted, cancellationToken);

        if (duplicateRoll)
        {
            throw new InvalidOperationException($"Student with roll number '{request.RollNumber}' already exists in this campus.");
        }

        // 5. Create Student entity
        var student = new Student
        {
            TenantId = tenantId,
            SchoolId = section.SchoolId,
            BranchId = section.BranchId,
            RollNumber = request.RollNumber.Trim().ToUpperInvariant(),
            FullName = request.FullName.Trim(),
            Gender = request.Gender?.Trim(),
            DateOfBirth = request.DateOfBirth,
            GuardianName = request.GuardianName?.Trim(),
            GuardianPhone = request.GuardianPhone?.Trim(),
            EmergencyPhone = request.EmergencyPhone?.Trim(),
            Notes = request.Notes?.Trim(),
            IsActive = true
        };

        _context.Students.Add(student);

        // 6. Create Initial Enrollment record
        var enrollment = new StudentEnrollment
        {
            TenantId = tenantId,
            SchoolId = section.SchoolId,
            BranchId = section.BranchId,
            Student = student,
            AcademicSessionId = session.Id,
            ClassSectionId = section.Id,
            EnrollmentDate = DateTime.UtcNow,
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        _context.StudentEnrollments.Add(enrollment);
        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStudentByIdAsync(student.Id, cancellationToken))!;
    }

    public async Task<StudentDto> UpdateStudentAsync(Guid id, UpdateStudentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var student = await _context.Students.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student with ID {id} not found.");

        // Check roll number uniqueness if changed
        if (!string.Equals(student.RollNumber, request.RollNumber.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            var duplicateRoll = await _context.Students.IgnoreQueryFilters()
                .AnyAsync(s => s.TenantId == tenantId && s.BranchId == student.BranchId && s.Id != id && s.RollNumber.ToLower() == request.RollNumber.Trim().ToLower() && !s.IsDeleted, cancellationToken);

            if (duplicateRoll)
                throw new InvalidOperationException($"Roll number '{request.RollNumber}' is already in use by another student.");

            student.RollNumber = request.RollNumber.Trim().ToUpperInvariant();
        }

        student.FullName = request.FullName.Trim();
        student.Gender = request.Gender?.Trim();
        student.DateOfBirth = request.DateOfBirth;
        student.GuardianName = request.GuardianName?.Trim();
        student.GuardianPhone = request.GuardianPhone?.Trim();
        student.EmergencyPhone = request.EmergencyPhone?.Trim();
        student.Notes = request.Notes?.Trim();
        student.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return (await GetStudentByIdAsync(id, cancellationToken))!;
    }

    public async Task<IReadOnlyList<StudentEnrollmentDto>> GetStudentEnrollmentsAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var enrollments = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .Include(e => e.AcademicSession)
            .Include(e => e.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .Where(e => e.StudentId == studentId && e.TenantId == tenantId && !e.IsDeleted)
            .OrderByDescending(e => e.EnrollmentDate)
            .ToListAsync(cancellationToken);

        return enrollments.Select(MapEnrollmentToDto).ToList();
    }

    public async Task<StudentEnrollmentDto> EnrollStudentAsync(Guid studentId, EnrollStudentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var student = await _context.Students.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == studentId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student with ID {studentId} not found.");

        var targetSection = await _context.ClassSections.IgnoreQueryFilters()
            .Include(s => s.GradeClass)
            .Include(s => s.Enrollments.Where(e => e.IsActive && !e.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == request.ClassSectionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (targetSection == null)
            throw new KeyNotFoundException($"Target class section with ID {request.ClassSectionId} not found.");

        if (targetSection.Enrollments.Count >= targetSection.Capacity)
        {
            throw new InvalidOperationException($"Target class section is at maximum capacity ({targetSection.Capacity}).");
        }

        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.AcademicSessionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null)
            throw new KeyNotFoundException($"Academic session with ID {request.AcademicSessionId} not found.");

        // Quota check: if student currently has no active enrollment, enrolling them consumes 1 student quota slot
        var hasActiveEnrollment = await _context.StudentEnrollments.IgnoreQueryFilters()
            .AnyAsync(e => e.StudentId == studentId && e.TenantId == tenantId && e.IsActive && !e.IsDeleted, cancellationToken);

        if (!hasActiveEnrollment)
        {
            await _entitlementService.EnsureWithinQuotaAsync(tenantId, LimitKey.MaxEnrolledStudents, 1, cancellationToken);
        }

        // Mark any current active enrollment for this session as promoted or superseded
        var currentActive = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Where(e => e.StudentId == studentId && e.AcademicSessionId == session.Id && e.IsActive && !e.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var ca in currentActive)
        {
            ca.IsActive = false;
            ca.Status = EnrollmentStatus.Promoted;
        }

        var newEnrollment = new StudentEnrollment
        {
            TenantId = tenantId,
            SchoolId = targetSection.SchoolId,
            BranchId = targetSection.BranchId,
            StudentId = student.Id,
            AcademicSessionId = session.Id,
            ClassSectionId = targetSection.Id,
            EnrollmentDate = DateTime.UtcNow,
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        student.IsActive = true;

        _context.StudentEnrollments.Add(newEnrollment);
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = targetSection.SchoolId,
            BranchId = targetSection.BranchId,
            Action = "Student.Enrolled",
            Category = "Academic",
            EntityType = nameof(StudentEnrollment),
            EntityId = newEnrollment.Id.ToString(),
            Summary = $"Enrolled student {student.FullName} into {targetSection.GradeClass?.Name} - {targetSection.SectionName}.",
            NewValues = new { StudentId = student.Id, StudentName = student.FullName, Section = targetSection.SectionName, SessionId = session.Id }
        });
        await _context.SaveChangesAsync(cancellationToken);

        var saved = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .Include(e => e.AcademicSession)
            .Include(e => e.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .FirstAsync(e => e.Id == newEnrollment.Id, cancellationToken);

        return MapEnrollmentToDto(saved);
    }

    public async Task<StudentEnrollmentDto> TransferSectionAsync(Guid studentId, Guid currentEnrollmentId, TransferSectionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        if (currentEnrollmentId == Guid.Empty)
        {
            throw new InvalidOperationException("This student has no active enrollment. Please enroll the student first.");
        }

        var currentEnrollment = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .FirstOrDefaultAsync(e => e.Id == currentEnrollmentId && e.StudentId == studentId && e.TenantId == tenantId && !e.IsDeleted, cancellationToken);

        if (currentEnrollment == null || !currentEnrollment.IsActive)
            throw new InvalidOperationException("This student has no active enrollment. Please enroll the student first.");

        var targetSection = await _context.ClassSections.IgnoreQueryFilters()
            .Include(s => s.GradeClass)
            .Include(s => s.Enrollments.Where(e => e.IsActive && !e.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == request.TargetClassSectionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (targetSection == null)
            throw new KeyNotFoundException($"Target class section with ID {request.TargetClassSectionId} not found.");

        if (targetSection.Enrollments.Count >= targetSection.Capacity)
        {
            throw new InvalidOperationException($"Target class section is at maximum capacity ({targetSection.Capacity}).");
        }

        // Close prior enrollment with transfer audit
        currentEnrollment.IsActive = false;
        currentEnrollment.Status = EnrollmentStatus.Transferred;
        currentEnrollment.TransferReason = request.Reason?.Trim() ?? "Section transfer";

        // Create new enrollment record preserving full history
        var newEnrollment = new StudentEnrollment
        {
            TenantId = tenantId,
            SchoolId = targetSection.SchoolId,
            BranchId = targetSection.BranchId,
            StudentId = studentId,
            AcademicSessionId = currentEnrollment.AcademicSessionId,
            ClassSectionId = targetSection.Id,
            EnrollmentDate = DateTime.UtcNow,
            Status = EnrollmentStatus.Active,
            IsActive = true
        };

        _context.StudentEnrollments.Add(newEnrollment);
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = targetSection.SchoolId,
            BranchId = targetSection.BranchId,
            Action = "Student.Transferred",
            Category = "Academic",
            EntityType = nameof(StudentEnrollment),
            EntityId = newEnrollment.Id.ToString(),
            Summary = $"Transferred student {currentEnrollment.Student?.FullName ?? studentId.ToString()} to {targetSection.GradeClass?.Name} - {targetSection.SectionName}.",
            OldValues = new { ClassSectionId = currentEnrollment.ClassSectionId, Status = nameof(EnrollmentStatus.Active) },
            NewValues = new { ClassSectionId = targetSection.Id, Section = targetSection.SectionName, Reason = currentEnrollment.TransferReason }
        });
        await _context.SaveChangesAsync(cancellationToken);

        var saved = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .Include(e => e.AcademicSession)
            .Include(e => e.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .FirstAsync(e => e.Id == newEnrollment.Id, cancellationToken);

        return MapEnrollmentToDto(saved);
    }

    public async Task<StudentEnrollmentDto> WithdrawStudentAsync(Guid studentId, Guid currentEnrollmentId, WithdrawStudentRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        if (currentEnrollmentId == Guid.Empty)
        {
            throw new InvalidOperationException("This student has no active enrollment to withdraw.");
        }

        var currentEnrollment = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .FirstOrDefaultAsync(e => e.Id == currentEnrollmentId && e.StudentId == studentId && e.TenantId == tenantId && !e.IsDeleted, cancellationToken);

        if (currentEnrollment == null || !currentEnrollment.IsActive)
            throw new InvalidOperationException("No active enrollment found to withdraw.");

        currentEnrollment.IsActive = false;
        currentEnrollment.Status = EnrollmentStatus.Withdrawn;
        currentEnrollment.TransferReason = request.Reason?.Trim() ?? "Student withdrawn";

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = currentEnrollment.SchoolId,
            BranchId = currentEnrollment.BranchId,
            Action = "Student.Withdrawn",
            Category = "Academic",
            EntityType = nameof(StudentEnrollment),
            EntityId = currentEnrollment.Id.ToString(),
            Summary = $"Withdrew student {currentEnrollment.Student?.FullName ?? studentId.ToString()} from enrollment.",
            OldValues = new { Status = nameof(EnrollmentStatus.Active), IsActive = true },
            NewValues = new { Status = nameof(EnrollmentStatus.Withdrawn), IsActive = false, Reason = currentEnrollment.TransferReason }
        });

        await _context.SaveChangesAsync(cancellationToken);

        var saved = await _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .Include(e => e.AcademicSession)
            .Include(e => e.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .FirstAsync(e => e.Id == currentEnrollment.Id, cancellationToken);

        return MapEnrollmentToDto(saved);
    }

    public async Task<ClassSectionRosterDto> GetSectionRosterAsync(Guid sectionId, Guid? sessionId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var section = await _context.ClassSections.IgnoreQueryFilters()
            .Include(s => s.GradeClass)
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException($"Class section with ID {sectionId} not found.");

        var query = _context.StudentEnrollments.IgnoreQueryFilters()
            .Include(e => e.Student)
            .Include(e => e.AcademicSession)
            .Include(e => e.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .Where(e => e.ClassSectionId == sectionId && e.TenantId == tenantId && e.IsActive && !e.IsDeleted);

        if (sessionId.HasValue)
        {
            query = query.Where(e => e.AcademicSessionId == sessionId.Value);
        }

        var enrollments = await query
            .OrderBy(e => e.Student != null ? e.Student.RollNumber : string.Empty)
            .ToListAsync(cancellationToken);

        var gradeName = section.GradeClass?.Name ?? string.Empty;
        var fullName = !string.IsNullOrEmpty(gradeName) ? $"{gradeName} - {section.SectionName}" : section.SectionName;

        return new ClassSectionRosterDto
        {
            ClassSectionId = section.Id,
            GradeName = gradeName,
            SectionName = section.SectionName,
            FullName = fullName,
            Capacity = section.Capacity,
            EnrolledCount = enrollments.Count,
            EnrolledStudents = enrollments.Select(MapEnrollmentToDto).ToList()
        };
    }

    private static StudentDto MapStudentToDto(Student s)
    {
        var activeEnrollment = s.Enrollments.FirstOrDefault(e => e.IsActive && !e.IsDeleted);
        var gradeName = activeEnrollment?.ClassSection?.GradeClass?.Name;
        var sectionName = activeEnrollment?.ClassSection?.SectionName;
        var sectionFull = gradeName != null && sectionName != null ? $"{gradeName} - {sectionName}" : sectionName;

        return new StudentDto
        {
            Id = s.Id,
            TenantId = s.TenantId,
            SchoolId = s.SchoolId,
            BranchId = s.BranchId,
            RollNumber = s.RollNumber,
            FullName = s.FullName,
            Gender = s.Gender,
            DateOfBirth = s.DateOfBirth,
            GuardianName = s.GuardianName,
            GuardianPhone = s.GuardianPhone,
            EmergencyPhone = s.EmergencyPhone,
            Notes = s.Notes,
            IsActive = s.IsActive,
            CurrentSessionId = activeEnrollment?.AcademicSessionId,
            CurrentSessionName = activeEnrollment?.AcademicSession?.Name,
            CurrentClassSectionId = activeEnrollment?.ClassSectionId,
            CurrentGradeName = gradeName,
            CurrentSectionName = sectionName,
            CurrentSectionFullName = sectionFull,
            CreatedAtUtc = s.CreatedAtUtc
        };
    }

    private static StudentEnrollmentDto MapEnrollmentToDto(StudentEnrollment e)
    {
        var gradeName = e.ClassSection?.GradeClass?.Name ?? string.Empty;
        var sectionName = e.ClassSection?.SectionName ?? string.Empty;
        var full = !string.IsNullOrEmpty(gradeName) ? $"{gradeName} - {sectionName}" : sectionName;

        return new StudentEnrollmentDto
        {
            Id = e.Id,
            StudentId = e.StudentId,
            StudentFullName = e.Student?.FullName ?? string.Empty,
            StudentRollNumber = e.Student?.RollNumber ?? string.Empty,
            AcademicSessionId = e.AcademicSessionId,
            SessionName = e.AcademicSession?.Name ?? string.Empty,
            ClassSectionId = e.ClassSectionId,
            GradeName = gradeName,
            SectionName = sectionName,
            FullSectionName = full,
            EnrollmentDate = e.EnrollmentDate,
            Status = e.Status.ToString(),
            TransferReason = e.TransferReason,
            IsActive = e.IsActive
        };
    }
}
