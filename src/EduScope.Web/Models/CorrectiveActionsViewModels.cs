using EduScope.Contracts.Quality;

namespace EduScope.Web.Models;

public class CorrectiveActionsIndexViewModel
{
    public CorrectiveActionBoardDto Board { get; set; } = new();
    public string ActiveTab { get; set; } = "all";
    public string? PriorityFilter { get; set; }
    public string? Search { get; set; }
    public string? SortBy { get; set; }

    public Guid? AssessmentInstanceId { get; set; }
    public Guid? CriterionId { get; set; }
    public string? SourceAssessmentTitle { get; set; }
    public bool OpenCreateModalOnLoad { get; set; }

    public List<CorrectiveActionAssigneeOptionDto> EligibleAssignees { get; set; } = new();
    public string MinDueDate { get; set; } = string.Empty;
    public string DefaultDueDate { get; set; } = string.Empty;

    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}

public class CorrectiveActionDetailsViewModel
{
    public CorrectiveActionDetailDto Action { get; set; } = new();
    public List<CorrectiveActionAssigneeOptionDto> EligibleAssignees { get; set; } = new();
    public string MinDueDate { get; set; } = string.Empty;
    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
