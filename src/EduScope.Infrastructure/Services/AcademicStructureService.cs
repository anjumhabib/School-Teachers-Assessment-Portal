using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Academic;
using EduScope.Domain.Entities.Academic;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class AcademicStructureService : IAcademicStructureService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IAuditService _auditService;

    public AcademicStructureService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IAuditService auditService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _auditService = auditService;
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId != Guid.Empty)
            return _tenantContext.TenantId;
        
        throw new UnauthorizedAccessException("Active tenant context is required.");
    }

    private async Task<(Guid SchoolId, Guid BranchId)> ResolveSchoolAndBranchAsync(Guid? branchId, CancellationToken cancellationToken)
    {
        var tenantId = ResolveTenantId();

        if (branchId.HasValue && branchId.Value != Guid.Empty)
        {
            var branch = await _context.Branches.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.Id == branchId.Value && b.TenantId == tenantId && !b.IsDeleted, cancellationToken);
            if (branch != null)
                return (branch.SchoolId, branch.Id);
        }

        if (_tenantContext.ActiveBranchId.HasValue)
        {
            var branch = await _context.Branches.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.Id == _tenantContext.ActiveBranchId.Value && b.TenantId == tenantId && !b.IsDeleted, cancellationToken);
            if (branch != null)
                return (branch.SchoolId, branch.Id);
        }

        // Default to first active branch in tenant
        var firstBranch = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.TenantId == tenantId && !b.IsDeleted, cancellationToken);

        if (firstBranch != null)
            return (firstBranch.SchoolId, firstBranch.Id);

        throw new InvalidOperationException("No branch found for the current tenant. Please create a school and branch first.");
    }

    #region Academic Sessions

    public async Task<IReadOnlyList<AcademicSessionDto>> GetSessionsAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var query = _context.AcademicSessions.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(s => s.BranchId == branchId.Value);
        }

        var sessions = await query
            .Include(s => s.Terms)
            .OrderByDescending(s => s.StartDate)
            .ToListAsync(cancellationToken);

        return sessions.Select(s => new AcademicSessionDto
        {
            Id = s.Id,
            TenantId = s.TenantId,
            SchoolId = s.SchoolId,
            BranchId = s.BranchId,
            Name = s.Name,
            Code = s.Code,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            IsCurrent = s.IsCurrent,
            IsClosed = s.IsClosed,
            TermsCount = s.Terms.Count(t => !t.IsDeleted),
            CreatedAtUtc = s.CreatedAtUtc
        }).ToList();
    }

    public async Task<AcademicSessionDto?> GetSessionByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var s = await _context.AcademicSessions.IgnoreQueryFilters()
            .Include(x => x.Terms)
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, cancellationToken);

        if (s == null) return null;

        return new AcademicSessionDto
        {
            Id = s.Id,
            TenantId = s.TenantId,
            SchoolId = s.SchoolId,
            BranchId = s.BranchId,
            Name = s.Name,
            Code = s.Code,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            IsCurrent = s.IsCurrent,
            IsClosed = s.IsClosed,
            TermsCount = s.Terms.Count(t => !t.IsDeleted),
            CreatedAtUtc = s.CreatedAtUtc
        };
    }

    public async Task<AcademicSessionDto> CreateSessionAsync(CreateAcademicSessionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var (schoolId, branchId) = await ResolveSchoolAndBranchAsync(request.BranchId, cancellationToken);

        if (request.EndDate <= request.StartDate)
        {
            throw new ArgumentException("Session End Date must be after Start Date.");
        }

        if (request.IsCurrent)
        {
            // Unset current flag on existing sessions for this branch
            var existingCurrent = await _context.AcademicSessions.IgnoreQueryFilters()
                .Where(s => s.TenantId == tenantId && s.BranchId == branchId && s.IsCurrent && !s.IsDeleted)
                .ToListAsync(cancellationToken);

            foreach (var es in existingCurrent)
            {
                es.IsCurrent = false;
            }
        }

        var session = new AcademicSession
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            Name = request.Name.Trim(),
            Code = request.Code?.Trim().ToUpperInvariant(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsCurrent = request.IsCurrent,
            IsClosed = false
        };

        _context.AcademicSessions.Add(session);
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            Action = "AcademicSession.Created",
            Category = "Academic",
            EntityType = nameof(AcademicSession),
            EntityId = session.Id.ToString(),
            Summary = $"Created academic session '{session.Name}' ({session.StartDate:yyyy-MM-dd} to {session.EndDate:yyyy-MM-dd}).",
            NewValues = new { session.Name, session.Code, session.StartDate, session.EndDate, session.IsCurrent }
        });
        await _context.SaveChangesAsync(cancellationToken);

        return (await GetSessionByIdAsync(session.Id, cancellationToken))!;
    }

    public async Task<AcademicSessionDto> UpdateSessionAsync(Guid id, UpdateAcademicSessionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null)
            throw new KeyNotFoundException($"Academic session with ID {id} not found.");

        if (request.EndDate <= request.StartDate)
            throw new ArgumentException("Session End Date must be after Start Date.");

        if (request.IsCurrent && !session.IsCurrent)
        {
            var otherCurrent = await _context.AcademicSessions.IgnoreQueryFilters()
                .Where(s => s.TenantId == tenantId && s.BranchId == session.BranchId && s.Id != id && s.IsCurrent && !s.IsDeleted)
                .ToListAsync(cancellationToken);

            foreach (var oc in otherCurrent)
            {
                oc.IsCurrent = false;
            }
        }

        var oldSessionValues = new { session.Name, session.Code, session.StartDate, session.EndDate, session.IsCurrent, session.IsClosed };
        session.Name = request.Name.Trim();
        session.Code = request.Code?.Trim().ToUpperInvariant();
        session.StartDate = request.StartDate;
        session.EndDate = request.EndDate;
        session.IsCurrent = request.IsCurrent;
        session.IsClosed = request.IsClosed;

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = session.SchoolId,
            BranchId = session.BranchId,
            Action = "AcademicSession.Updated",
            Category = "Academic",
            EntityType = nameof(AcademicSession),
            EntityId = session.Id.ToString(),
            Summary = $"Updated academic session '{session.Name}'.",
            OldValues = oldSessionValues,
            NewValues = new { session.Name, session.Code, session.StartDate, session.EndDate, session.IsCurrent, session.IsClosed }
        });

        await _context.SaveChangesAsync(cancellationToken);
        return (await GetSessionByIdAsync(session.Id, cancellationToken))!;
    }

    public async Task<bool> SetCurrentSessionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null) return false;

        var others = await _context.AcademicSessions.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && s.BranchId == session.BranchId && s.IsCurrent && s.Id != id && !s.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var o in others)
        {
            o.IsCurrent = false;
        }

        var wasCurrent = session.IsCurrent;
        session.IsCurrent = true;
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = session.SchoolId,
            BranchId = session.BranchId,
            Action = "AcademicSession.Activated",
            Category = "Academic",
            EntityType = nameof(AcademicSession),
            EntityId = session.Id.ToString(),
            Summary = $"Set academic session '{session.Name}' as the current active session.",
            OldValues = new { IsCurrent = wasCurrent },
            NewValues = new { IsCurrent = true, session.Name }
        });
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    #endregion

    #region Terms

    public async Task<IReadOnlyList<AcademicTermDto>> GetTermsAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var terms = await _context.AcademicTerms.IgnoreQueryFilters()
            .Where(t => t.AcademicSessionId == sessionId && t.TenantId == tenantId && !t.IsDeleted)
            .OrderBy(t => t.StartDate)
            .ToListAsync(cancellationToken);

        return terms.Select(t => new AcademicTermDto
        {
            Id = t.Id,
            AcademicSessionId = t.AcademicSessionId,
            Name = t.Name,
            StartDate = t.StartDate,
            EndDate = t.EndDate,
            WeightagePercentage = t.WeightagePercentage
        }).ToList();
    }

    public async Task<AcademicTermDto> CreateTermAsync(CreateAcademicTermRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.AcademicSessionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null)
            throw new KeyNotFoundException($"Academic session with ID {request.AcademicSessionId} not found.");

        var term = new AcademicTerm
        {
            TenantId = tenantId,
            SchoolId = session.SchoolId,
            BranchId = session.BranchId,
            AcademicSessionId = session.Id,
            Name = request.Name.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            WeightagePercentage = request.WeightagePercentage
        };

        _context.AcademicTerms.Add(term);
        await _context.SaveChangesAsync(cancellationToken);

        return new AcademicTermDto
        {
            Id = term.Id,
            AcademicSessionId = term.AcademicSessionId,
            Name = term.Name,
            StartDate = term.StartDate,
            EndDate = term.EndDate,
            WeightagePercentage = term.WeightagePercentage
        };
    }

    #endregion

    #region Grades

    public async Task<IReadOnlyList<GradeClassDto>> GetGradesAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var query = _context.GradeClasses.IgnoreQueryFilters()
            .Where(g => g.TenantId == tenantId && !g.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(g => g.BranchId == branchId.Value);
        }

        var grades = await query
            .Include(g => g.Sections.Where(s => !s.IsDeleted))
            .OrderBy(g => g.DisplayOrder)
            .ThenBy(g => g.Name)
            .ToListAsync(cancellationToken);

        return grades.Select(g => new GradeClassDto
        {
            Id = g.Id,
            TenantId = g.TenantId,
            SchoolId = g.SchoolId,
            BranchId = g.BranchId,
            Name = g.Name,
            Stage = g.Stage,
            DisplayOrder = g.DisplayOrder,
            SectionsCount = g.Sections.Count
        }).ToList();
    }

    public async Task<GradeClassDto> CreateGradeAsync(CreateGradeRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var (schoolId, branchId) = await ResolveSchoolAndBranchAsync(request.BranchId, cancellationToken);

        var grade = new GradeClass
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            Name = request.Name.Trim(),
            Stage = request.Stage?.Trim(),
            DisplayOrder = request.DisplayOrder
        };

        _context.GradeClasses.Add(grade);
        await _context.SaveChangesAsync(cancellationToken);

        return new GradeClassDto
        {
            Id = grade.Id,
            TenantId = grade.TenantId,
            SchoolId = grade.SchoolId,
            BranchId = grade.BranchId,
            Name = grade.Name,
            Stage = grade.Stage,
            DisplayOrder = grade.DisplayOrder,
            SectionsCount = 0
        };
    }

    #endregion

    #region Sections

    public async Task<IReadOnlyList<ClassSectionDto>> GetSectionsAsync(Guid? gradeId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var query = _context.ClassSections.IgnoreQueryFilters()
            .Where(cs => cs.TenantId == tenantId && !cs.IsDeleted);

        if (gradeId.HasValue)
        {
            query = query.Where(cs => cs.GradeClassId == gradeId.Value);
        }

        if (branchId.HasValue)
        {
            query = query.Where(cs => cs.BranchId == branchId.Value);
        }

        var sections = await query
            .Include(cs => cs.GradeClass)
            .Include(cs => cs.Enrollments.Where(e => !e.IsDeleted && e.IsActive))
            .OrderBy(cs => cs.GradeClass != null ? cs.GradeClass.DisplayOrder : 0)
            .ThenBy(cs => cs.SectionName)
            .ToListAsync(cancellationToken);

        // Fetch teacher names
        var teacherIds = sections.Where(s => s.ClassTeacherUserId.HasValue).Select(s => s.ClassTeacherUserId!.Value).Distinct().ToList();
        var teachers = await _context.DomainUsers.IgnoreQueryFilters()
            .Where(u => teacherIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return sections.Select(cs => new ClassSectionDto
        {
            Id = cs.Id,
            TenantId = cs.TenantId,
            SchoolId = cs.SchoolId,
            BranchId = cs.BranchId,
            GradeClassId = cs.GradeClassId,
            GradeClassName = cs.GradeClass?.Name ?? string.Empty,
            SectionName = cs.SectionName,
            FullName = cs.GradeClass != null ? $"{cs.GradeClass.Name} - {cs.SectionName}" : cs.SectionName,
            RoomNumber = cs.RoomNumber,
            ClassTeacherUserId = cs.ClassTeacherUserId,
            ClassTeacherName = cs.ClassTeacherUserId.HasValue && teachers.TryGetValue(cs.ClassTeacherUserId.Value, out var tName) ? tName : null,
            Capacity = cs.Capacity,
            EnrolledStudentsCount = cs.Enrollments.Count
        }).ToList();
    }

    public async Task<ClassSectionDto?> GetSectionByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var cs = await _context.ClassSections.IgnoreQueryFilters()
            .Include(x => x.GradeClass)
            .Include(x => x.Enrollments.Where(e => !e.IsDeleted && e.IsActive))
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, cancellationToken);

        if (cs == null) return null;

        string? teacherName = null;
        if (cs.ClassTeacherUserId.HasValue)
        {
            var teacher = await _context.DomainUsers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.Id == cs.ClassTeacherUserId.Value, cancellationToken);
            teacherName = teacher?.FullName;
        }

        return new ClassSectionDto
        {
            Id = cs.Id,
            TenantId = cs.TenantId,
            SchoolId = cs.SchoolId,
            BranchId = cs.BranchId,
            GradeClassId = cs.GradeClassId,
            GradeClassName = cs.GradeClass?.Name ?? string.Empty,
            SectionName = cs.SectionName,
            FullName = cs.GradeClass != null ? $"{cs.GradeClass.Name} - {cs.SectionName}" : cs.SectionName,
            RoomNumber = cs.RoomNumber,
            ClassTeacherUserId = cs.ClassTeacherUserId,
            ClassTeacherName = teacherName,
            Capacity = cs.Capacity,
            EnrolledStudentsCount = cs.Enrollments.Count
        };
    }

    public async Task<ClassSectionDto> CreateSectionAsync(CreateSectionRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var grade = await _context.GradeClasses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == request.GradeClassId && g.TenantId == tenantId && !g.IsDeleted, cancellationToken);

        if (grade == null)
            throw new KeyNotFoundException($"Grade with ID {request.GradeClassId} not found.");

        var existing = await _context.ClassSections.IgnoreQueryFilters()
            .AnyAsync(s => s.GradeClassId == request.GradeClassId && s.SectionName.ToLower() == request.SectionName.Trim().ToLower() && !s.IsDeleted, cancellationToken);

        if (existing)
            throw new InvalidOperationException($"Section '{request.SectionName}' already exists in {grade.Name}.");

        var section = new ClassSection
        {
            TenantId = tenantId,
            SchoolId = grade.SchoolId,
            BranchId = grade.BranchId,
            GradeClassId = grade.Id,
            SectionName = request.SectionName.Trim().ToUpperInvariant(),
            RoomNumber = request.RoomNumber?.Trim(),
            Capacity = request.Capacity > 0 ? request.Capacity : 40,
            ClassTeacherUserId = request.ClassTeacherUserId
        };

        _context.ClassSections.Add(section);
        await _context.SaveChangesAsync(cancellationToken);

        return (await GetSectionByIdAsync(section.Id, cancellationToken))!;
    }

    #endregion

    #region Subjects

    public async Task<IReadOnlyList<SubjectDto>> GetSubjectsAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var query = _context.SubjectMasters.IgnoreQueryFilters()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(s => s.BranchId == branchId.Value);
        }

        var subjects = await query
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);

        return subjects.Select(s => new SubjectDto
        {
            Id = s.Id,
            TenantId = s.TenantId,
            SchoolId = s.SchoolId,
            BranchId = s.BranchId,
            Code = s.Code,
            Name = s.Name,
            Department = s.Department,
            Description = s.Description
        }).ToList();
    }

    public async Task<SubjectDto?> GetSubjectByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var s = await _context.SubjectMasters.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId && !x.IsDeleted, cancellationToken);

        if (s == null) return null;

        return new SubjectDto
        {
            Id = s.Id,
            TenantId = s.TenantId,
            SchoolId = s.SchoolId,
            BranchId = s.BranchId,
            Code = s.Code,
            Name = s.Name,
            Department = s.Department,
            Description = s.Description
        };
    }

    public async Task<SubjectDto> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var (schoolId, branchId) = await ResolveSchoolAndBranchAsync(request.BranchId, cancellationToken);

        var existing = await _context.SubjectMasters.IgnoreQueryFilters()
            .AnyAsync(s => s.TenantId == tenantId && s.BranchId == branchId && s.Code.ToLower() == request.Code.Trim().ToLower() && !s.IsDeleted, cancellationToken);

        if (existing)
            throw new InvalidOperationException($"Subject with code '{request.Code}' already exists in this branch.");

        var subject = new SubjectMaster
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            Code = request.Code.Trim().ToUpperInvariant(),
            Name = request.Name.Trim(),
            Department = request.Department?.Trim(),
            Description = request.Description?.Trim()
        };

        _context.SubjectMasters.Add(subject);
        await _context.SaveChangesAsync(cancellationToken);

        return (await GetSubjectByIdAsync(subject.Id, cancellationToken))!;
    }

    #endregion

    #region Teacher-Subject Mappings

    public async Task<IReadOnlyList<TeacherSubjectMappingDto>> GetTeacherSubjectMappingsAsync(Guid? sessionId = null, Guid? sectionId = null, Guid? teacherId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var query = _context.TeacherSubjectMappings.IgnoreQueryFilters()
            .Where(m => m.TenantId == tenantId && !m.IsDeleted);

        if (sessionId.HasValue) query = query.Where(m => m.AcademicSessionId == sessionId.Value);
        if (sectionId.HasValue) query = query.Where(m => m.ClassSectionId == sectionId.Value);
        if (teacherId.HasValue) query = query.Where(m => m.TeacherUserId == teacherId.Value);

        var mappings = await query
            .Include(m => m.AcademicSession)
            .Include(m => m.ClassSection)
                .ThenInclude(cs => cs!.GradeClass)
            .Include(m => m.Subject)
            .OrderBy(m => m.ClassSection != null && m.ClassSection.GradeClass != null ? m.ClassSection.GradeClass.DisplayOrder : 0)
            .ThenBy(m => m.Subject != null ? m.Subject.Name : string.Empty)
            .ToListAsync(cancellationToken);

        var userIds = mappings.Select(m => m.TeacherUserId).Distinct().ToList();
        var users = await _context.DomainUsers.IgnoreQueryFilters()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        return mappings.Select(m =>
        {
            users.TryGetValue(m.TeacherUserId, out var teacher);
            var gradeName = m.ClassSection?.GradeClass?.Name ?? string.Empty;
            var sectionName = m.ClassSection?.SectionName ?? string.Empty;
            var sectionFull = !string.IsNullOrEmpty(gradeName) ? $"{gradeName} - {sectionName}" : sectionName;

            return new TeacherSubjectMappingDto
            {
                Id = m.Id,
                TenantId = m.TenantId,
                SchoolId = m.SchoolId,
                BranchId = m.BranchId,
                AcademicSessionId = m.AcademicSessionId,
                SessionName = m.AcademicSession?.Name ?? string.Empty,
                ClassSectionId = m.ClassSectionId,
                SectionFullName = sectionFull,
                GradeName = gradeName,
                SectionName = sectionName,
                SubjectId = m.SubjectId,
                SubjectName = m.Subject?.Name ?? string.Empty,
                SubjectCode = m.Subject?.Code ?? string.Empty,
                TeacherUserId = m.TeacherUserId,
                TeacherName = teacher?.FullName ?? "Unknown Teacher",
                TeacherEmail = teacher?.Email ?? string.Empty
            };
        }).ToList();
    }

    public async Task<TeacherSubjectMappingDto> CreateTeacherSubjectMappingAsync(CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var section = await _context.ClassSections.IgnoreQueryFilters()
            .Include(s => s.GradeClass)
            .FirstOrDefaultAsync(s => s.Id == request.ClassSectionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (section == null)
            throw new KeyNotFoundException($"Class section with ID {request.ClassSectionId} not found.");

        var subject = await _context.SubjectMasters.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (subject == null)
            throw new KeyNotFoundException($"Subject with ID {request.SubjectId} not found.");

        var session = await _context.AcademicSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.AcademicSessionId && s.TenantId == tenantId && !s.IsDeleted, cancellationToken);

        if (session == null)
            throw new KeyNotFoundException($"Academic session with ID {request.AcademicSessionId} not found.");

        // Check if this Section + Subject is already mapped in this session
        var existing = await _context.TeacherSubjectMappings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.AcademicSessionId == request.AcademicSessionId &&
                                      m.ClassSectionId == request.ClassSectionId &&
                                      m.SubjectId == request.SubjectId &&
                                      !m.IsDeleted, cancellationToken);

        if (existing != null)
        {
            var prevTeacherId = existing.TeacherUserId;
            // Update assigned teacher
            existing.TeacherUserId = request.TeacherUserId;
            _auditService.Stage(new AuditEntryRequest
            {
                TenantId = tenantId,
                SchoolId = existing.SchoolId,
                BranchId = existing.BranchId,
                Action = "TeacherScope.Assigned",
                Category = "Academic",
                EntityType = nameof(TeacherSubjectMapping),
                EntityId = existing.Id.ToString(),
                Summary = $"Updated teacher assignment for {subject.Name} in section {section.SectionName}.",
                OldValues = new { TeacherUserId = prevTeacherId },
                NewValues = new { TeacherUserId = request.TeacherUserId, Subject = subject.Name, Section = section.SectionName }
            });
            await _context.SaveChangesAsync(cancellationToken);
            var updated = (await GetTeacherSubjectMappingsAsync(session.Id, section.Id, null, cancellationToken))
                .First(m => m.Id == existing.Id);
            return updated;
        }

        var mapping = new TeacherSubjectMapping
        {
            TenantId = tenantId,
            SchoolId = section.SchoolId,
            BranchId = section.BranchId,
            AcademicSessionId = session.Id,
            ClassSectionId = section.Id,
            SubjectId = subject.Id,
            TeacherUserId = request.TeacherUserId
        };

        _context.TeacherSubjectMappings.Add(mapping);
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = section.SchoolId,
            BranchId = section.BranchId,
            Action = "TeacherScope.Assigned",
            Category = "Academic",
            EntityType = nameof(TeacherSubjectMapping),
            EntityId = mapping.Id.ToString(),
            Summary = $"Assigned teacher to {subject.Name} in section {section.SectionName}.",
            NewValues = new { TeacherUserId = request.TeacherUserId, Subject = subject.Name, Section = section.SectionName }
        });
        await _context.SaveChangesAsync(cancellationToken);

        var result = (await GetTeacherSubjectMappingsAsync(session.Id, section.Id, null, cancellationToken))
            .First(m => m.Id == mapping.Id);
        return result;
    }

    public async Task<bool> DeleteTeacherSubjectMappingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var mapping = await _context.TeacherSubjectMappings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.Id == id && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (mapping == null) return false;

        mapping.IsDeleted = true;
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenantId,
            SchoolId = mapping.SchoolId,
            BranchId = mapping.BranchId,
            Action = "TeacherScope.Removed",
            Category = "Academic",
            EntityType = nameof(TeacherSubjectMapping),
            EntityId = mapping.Id.ToString(),
            Summary = "Removed teacher subject assignment.",
            OldValues = new { mapping.TeacherUserId, mapping.SubjectId, mapping.ClassSectionId }
        });
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    #endregion

    #region Summary

    public async Task<AcademicStructureSummaryDto> GetSummaryAsync(Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var sessionQuery = _context.AcademicSessions.IgnoreQueryFilters().Where(s => s.TenantId == tenantId && !s.IsDeleted);
        var gradeQuery = _context.GradeClasses.IgnoreQueryFilters().Where(g => g.TenantId == tenantId && !g.IsDeleted);
        var sectionQuery = _context.ClassSections.IgnoreQueryFilters().Where(s => s.TenantId == tenantId && !s.IsDeleted);
        var subjectQuery = _context.SubjectMasters.IgnoreQueryFilters().Where(s => s.TenantId == tenantId && !s.IsDeleted);
        var mappingQuery = _context.TeacherSubjectMappings.IgnoreQueryFilters().Where(m => m.TenantId == tenantId && !m.IsDeleted);

        if (branchId.HasValue)
        {
            sessionQuery = sessionQuery.Where(s => s.BranchId == branchId.Value);
            gradeQuery = gradeQuery.Where(g => g.BranchId == branchId.Value);
            sectionQuery = sectionQuery.Where(s => s.BranchId == branchId.Value);
            subjectQuery = subjectQuery.Where(s => s.BranchId == branchId.Value);
            mappingQuery = mappingQuery.Where(m => m.BranchId == branchId.Value);
        }

        var currentSession = await sessionQuery.FirstOrDefaultAsync(s => s.IsCurrent, cancellationToken);

        return new AcademicStructureSummaryDto
        {
            TotalSessions = await sessionQuery.CountAsync(cancellationToken),
            CurrentSessionName = currentSession?.Name ?? "None Set",
            TotalGrades = await gradeQuery.CountAsync(cancellationToken),
            TotalSections = await sectionQuery.CountAsync(cancellationToken),
            TotalSubjects = await subjectQuery.CountAsync(cancellationToken),
            TotalOfferings = await mappingQuery.CountAsync(cancellationToken)
        };
    }

    #endregion
}
