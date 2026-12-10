using EduScope.Contracts.Academic;
using EduScope.Contracts.Staff;
using EduScope.Contracts.Tenancy;

namespace EduScope.Web.Models;

public class StaffIndexViewModel
{
    public IReadOnlyList<StaffDto> StaffList { get; set; } = new List<StaffDto>();
    public IReadOnlyList<BranchDto> Branches { get; set; } = new List<BranchDto>();
    public IReadOnlyList<GradeClassDto> Grades { get; set; } = new List<GradeClassDto>();
    public IReadOnlyList<SubjectDto> Subjects { get; set; } = new List<SubjectDto>();
    public IReadOnlyList<string> AssignableRoles { get; set; } = new List<string>();
    public Guid CurrentUserId { get; set; }
    public bool CanManageStaff { get; set; }
    public string? SelectedRole { get; set; }
    public Guid? SelectedBranchId { get; set; }
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
