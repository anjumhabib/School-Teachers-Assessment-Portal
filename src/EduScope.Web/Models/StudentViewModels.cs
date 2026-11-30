using EduScope.Contracts.Academic;
using EduScope.Contracts.Students;
using EduScope.Contracts.Tenancy;

namespace EduScope.Web.Models;

public class StudentsIndexViewModel
{
    public IReadOnlyList<StudentDto> Students { get; set; } = new List<StudentDto>();
    public IReadOnlyList<BranchDto> Branches { get; set; } = new List<BranchDto>();
    public IReadOnlyList<AcademicSessionDto> Sessions { get; set; } = new List<AcademicSessionDto>();
    public IReadOnlyList<ClassSectionDto> Sections { get; set; } = new List<ClassSectionDto>();
    public Guid? SelectedSectionId { get; set; }
    public Guid? SelectedBranchId { get; set; }
    public string? SearchTerm { get; set; }
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
