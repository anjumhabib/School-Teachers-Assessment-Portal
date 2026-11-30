using EduScope.Contracts.Academic;
using EduScope.Contracts.Tenancy;

namespace EduScope.Web.Models;

public class AcademicIndexViewModel
{
    public AcademicStructureSummaryDto Summary { get; set; } = new();
    public IReadOnlyList<AcademicSessionDto> Sessions { get; set; } = new List<AcademicSessionDto>();
    public IReadOnlyList<GradeClassDto> Grades { get; set; } = new List<GradeClassDto>();
    public IReadOnlyList<ClassSectionDto> Sections { get; set; } = new List<ClassSectionDto>();
    public IReadOnlyList<SubjectDto> Subjects { get; set; } = new List<SubjectDto>();
    public IReadOnlyList<TeacherSubjectMappingDto> Mappings { get; set; } = new List<TeacherSubjectMappingDto>();
    public IReadOnlyList<BranchDto> Branches { get; set; } = new List<BranchDto>();
    public string ActiveTab { get; set; } = "sections";
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
