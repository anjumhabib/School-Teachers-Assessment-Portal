using EduScope.Contracts.Observations;

namespace EduScope.Web.Models;

public class ObservationsIndexViewModel
{
    public bool IsTeacherMode { get; set; }
    public bool IsSupervisorMode { get; set; }
    public bool CanRelease { get; set; }
    public bool HasTeacherRole { get; set; }
    public string ActiveTab { get; set; } = "all";
    public string? Search { get; set; }

    public IReadOnlyList<ObservationSummaryDto> TeacherObservations { get; set; } = Array.Empty<ObservationSummaryDto>();
    public IReadOnlyList<ObservationSummaryDto> AwaitingReleaseObservations { get; set; } = Array.Empty<ObservationSummaryDto>();
    public IReadOnlyList<ObservationSummaryDto> SupervisoryObservations { get; set; } = Array.Empty<ObservationSummaryDto>();

    public int TotalTeacherCount { get; set; }
    public int UnacknowledgedTeacherCount { get; set; }
    public int AcknowledgedTeacherCount { get; set; }

    public int AwaitingReleaseCount { get; set; }
    public int ReleasedSupervisoryCount { get; set; }
    public int AcknowledgedSupervisoryCount { get; set; }

    public string? SuccessMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
