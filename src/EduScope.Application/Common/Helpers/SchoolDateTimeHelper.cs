namespace EduScope.Application.Common.Helpers;

/// <summary>
/// Provides school calendar and time zone aware date calculations.
/// Ensures that school local dates (e.g. Pakistan Standard Time, UTC+5)
/// are correctly determined rather than relying on raw UTC dates.
/// </summary>
public static class SchoolDateTimeHelper
{
    public const string DefaultTimeZoneId = "Pakistan Standard Time";

    /// <summary>
    /// Resolves the TimeZoneInfo, with resilient fallback across Windows and Linux platforms.
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId = null)
    {
        var tzId = !string.IsNullOrWhiteSpace(timeZoneId) ? timeZoneId.Trim() : DefaultTimeZoneId;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(tzId);
        }
        catch
        {
            try
            {
                // Cross-platform IANA/Windows conversion
                if (TimeZoneInfo.TryConvertIanaIdToWindowsId(tzId, out var windowsId))
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                }
                if (TimeZoneInfo.TryConvertWindowsIdToIanaId(tzId, out var ianaId))
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(ianaId);
                }
            }
            catch { }

            // Safe fallback to +05:00 (PKT)
            return TimeZoneInfo.CreateCustomTimeZone("PKT_Fallback", TimeSpan.FromHours(5), "Pakistan Standard Time", "PKT");
        }
    }

    /// <summary>
    /// Gets the current local date and time for the given or default school time zone.
    /// </summary>
    public static DateTime GetLocalNow(string? timeZoneId = null)
        => GetLocalNow(timeZoneId, TimeProvider.System);

    /// <summary>
    /// Gets the current local date and time for the given or default school time zone using an explicit <see cref="TimeProvider"/>.
    /// </summary>
    public static DateTime GetLocalNow(string? timeZoneId, TimeProvider? timeProvider)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var utcNow = (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        return TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);
    }

    /// <summary>
    /// Gets today's calendar date (time set to 00:00:00) in the given or default school time zone.
    /// </summary>
    public static DateTime GetLocalToday(string? timeZoneId = null)
        => GetLocalNow(timeZoneId, TimeProvider.System).Date;

    /// <summary>
    /// Gets today's calendar date (time set to 00:00:00) in the given or default school time zone using an explicit <see cref="TimeProvider"/>.
    /// </summary>
    public static DateTime GetLocalToday(string? timeZoneId, TimeProvider? timeProvider)
        => GetLocalNow(timeZoneId, timeProvider).Date;
}
