using System.Globalization;
using System.Text.Json;

namespace EduScope.Application.Common.Helpers;

public static class SchoolSettingsPolicyHelper
{
    public const string DefaultWorkingDaysCsv = "Mon,Tue,Wed,Thu,Fri";

    private static readonly Dictionary<string, DayOfWeek> DayTokenMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mon"] = DayOfWeek.Monday,
        ["Monday"] = DayOfWeek.Monday,
        ["Tue"] = DayOfWeek.Tuesday,
        ["Tuesday"] = DayOfWeek.Tuesday,
        ["Wed"] = DayOfWeek.Wednesday,
        ["Wednesday"] = DayOfWeek.Wednesday,
        ["Thu"] = DayOfWeek.Thursday,
        ["Thursday"] = DayOfWeek.Thursday,
        ["Fri"] = DayOfWeek.Friday,
        ["Friday"] = DayOfWeek.Friday,
        ["Sat"] = DayOfWeek.Saturday,
        ["Saturday"] = DayOfWeek.Saturday,
        ["Sun"] = DayOfWeek.Sunday,
        ["Sunday"] = DayOfWeek.Sunday
    };

    private static readonly (DayOfWeek Day, string Token)[] OrderedDays =
    [
        (DayOfWeek.Monday, "Mon"),
        (DayOfWeek.Tuesday, "Tue"),
        (DayOfWeek.Wednesday, "Wed"),
        (DayOfWeek.Thursday, "Thu"),
        (DayOfWeek.Friday, "Fri"),
        (DayOfWeek.Saturday, "Sat"),
        (DayOfWeek.Sunday, "Sun")
    ];

    public static HashSet<DayOfWeek> ParseWorkingDays(string? workingDaysCsv)
    {
        var result = new HashSet<DayOfWeek>();
        if (!string.IsNullOrWhiteSpace(workingDaysCsv))
        {
            foreach (var raw in workingDaysCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (DayTokenMap.TryGetValue(raw, out var day))
                {
                    result.Add(day);
                }
            }
        }

        if (result.Count == 0)
        {
            result.Add(DayOfWeek.Monday);
            result.Add(DayOfWeek.Tuesday);
            result.Add(DayOfWeek.Wednesday);
            result.Add(DayOfWeek.Thursday);
            result.Add(DayOfWeek.Friday);
        }

        return result;
    }

    public static string NormalizeWorkingDays(IEnumerable<string>? tokens)
    {
        var parsed = new HashSet<DayOfWeek>();
        if (tokens != null)
        {
            foreach (var raw in tokens)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                if (!DayTokenMap.TryGetValue(raw.Trim(), out var day))
                    throw new InvalidOperationException($"Invalid working day '{raw}'.");
                parsed.Add(day);
            }
        }

        if (parsed.Count == 0)
            throw new InvalidOperationException("At least one working day must be selected.");

        return string.Join(',', OrderedDays.Where(x => parsed.Contains(x.Day)).Select(x => x.Token));
    }

    public static HashSet<DateTime> ParseHolidays(string? holidaysJson)
    {
        var result = new HashSet<DateTime>();
        if (string.IsNullOrWhiteSpace(holidaysJson))
            return result;

        try
        {
            var items = JsonSerializer.Deserialize<List<string>>(holidaysJson);
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (DateTime.TryParseExact(item?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    {
                        result.Add(dt.Date);
                    }
                }
            }
        }
        catch
        {
            // Ignore malformed legacy strings safely
        }

        return result;
    }

    public static string? NormalizeHolidaysJson(IEnumerable<string>? dateStrings)
    {
        if (dateStrings == null)
            return null;

        var dates = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var raw in dateStrings)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var trimmed = raw.Trim();
            if (!DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                throw new InvalidOperationException($"Invalid holiday date '{raw}'. Expected format YYYY-MM-DD.");

            dates.Add(dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (dates.Count > 100)
            throw new InvalidOperationException("A maximum of 100 school holidays can be configured.");

        return dates.Count == 0 ? null : JsonSerializer.Serialize(dates.ToList());
    }

    public static string ValidateEscalationRole(string? role)
    {
        var normalized = role?.Trim() ?? "Principal";
        return normalized switch
        {
            "Principal" => "Principal",
            "SeniorCoordinator" => "SeniorCoordinator",
            "Both" => "Both",
            _ => throw new InvalidOperationException("Escalation recipient must be Principal, SeniorCoordinator, or Both.")
        };
    }

    public static string ValidateTimeZone(string? timeZoneId)
    {
        var trimmed = string.IsNullOrWhiteSpace(timeZoneId)
            ? SchoolDateTimeHelper.DefaultTimeZoneId
            : timeZoneId.Trim();

        // Verify resolvable on Windows/Linux
        _ = SchoolDateTimeHelper.ResolveTimeZone(trimmed);
        return trimmed;
    }
}
