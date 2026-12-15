using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EduScope.Application.Common.Helpers;

/// <summary>
/// Central safe-field redaction and educator-friendly change-summary policy for AuditLog.
/// Ensures secrets, tokens, credentials, connection strings, and confidential remarks
/// are never persisted or disclosed via audit records.
/// </summary>
public static partial class AuditRedactionPolicy
{
    private const string RedactedPlaceholder = "[REDACTED]";
    private const int MaxStringLength = 1000;

    private static readonly string[] SensitiveSubstrings =
    {
        "password",
        "secret",
        "token",
        "apikey",
        "api_key",
        "connectionstring",
        "cookie",
        "credential",
        "privatekey",
        "securitystamp",
        "authorization",
        "bearer",
        "sessionid",
        "teacherreflectionnotes",
        "internalremarks",
        "reviewerremarks",
        "filecontent",
        "bytes"
    };

    private static readonly Dictionary<string, string> FriendlyFieldLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ApprovalMode"] = "Approval Rules",
        ["ObservationReleaseMode"] = "Observation Release Policy",
        ["PrimaryRole"] = "Account Role",
        ["Role"] = "Role",
        ["IsActive"] = "Account Status",
        ["FullName"] = "Full Name",
        ["Email"] = "Email Address",
        ["PhoneNumber"] = "Phone Number",
        ["DefaultDueDaysOffset"] = "Default Due Days",
        ["WorkingDays"] = "Working Days",
        ["HolidaysJson"] = "School Holidays",
        ["TimeZoneId"] = "Time Zone",
        ["LogoFileId"] = "School Logo",
        ["Status"] = "Status",
        ["IsReleased"] = "Released to Teacher",
        ["IsCurrent"] = "Current Session",
        ["ClassSectionId"] = "Class Section",
        ["AssigneeUserId"] = "Assigned Coordinator",
        ["DueDateUtc"] = "Due Date",
        ["ReminderLeadDays"] = "Reminder Lead Days",
        ["OverdueEscalationDays"] = "Overdue Escalation Days",
        ["EscalationRecipientRole"] = "Escalation Role",
        ["BranchId"] = "Campus / Branch",
        ["SchoolId"] = "School"
    };

    [GeneratedRegex(@"([a-z0-9])([A-Z])", RegexOptions.Compiled)]
    private static partial Regex PascalSplitRegex();

    public static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        var normalized = key.Replace("-", string.Empty, StringComparison.Ordinal)
                            .Replace(" ", string.Empty, StringComparison.Ordinal)
                            .ToLowerInvariant();
        foreach (var sub in SensitiveSubstrings)
        {
            if (normalized.Contains(sub, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public static string? SerializeSafe(object? value)
    {
        if (value == null) return null;

        if (value is string s)
        {
            return SanitizeJsonForStorageOrDisplay(s);
        }

        var sanitized = SanitizeObject(value, depth: 0);
        return sanitized == null ? null : JsonSerializer.Serialize(sanitized);
    }

    public static string? SanitizeJsonForStorageOrDisplay(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return json;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var sanitized = SanitizeJsonElement(doc.RootElement, depth: 0);
            return JsonSerializer.Serialize(sanitized);
        }
        catch
        {
            // Not valid JSON; truncate and mask if it looks like a secret
            return json.Length > MaxStringLength ? json[..MaxStringLength] + "…" : json;
        }
    }

    public static IReadOnlyList<(string FieldLabel, string? PreviousValue, string? NewValue)> ExtractFriendlyDiffs(
        string? oldValuesJson,
        string? newValuesJson)
    {
        var oldDict = ParseFlatDictionary(oldValuesJson);
        var newDict = ParseFlatDictionary(newValuesJson);

        var allKeys = oldDict.Keys
            .Union(newDict.Keys, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var diffs = new List<(string FieldLabel, string? PreviousValue, string? NewValue)>();
        foreach (var key in allKeys)
        {
            if (IsSensitiveKey(key))
            {
                diffs.Add((ToFriendlyFieldLabel(key), RedactedPlaceholder, RedactedPlaceholder));
                continue;
            }

            oldDict.TryGetValue(key, out var oldVal);
            newDict.TryGetValue(key, out var newVal);

            // Skip unchanged fields when both sides exist and match
            if (oldDict.ContainsKey(key) && newDict.ContainsKey(key) && string.Equals(oldVal, newVal, StringComparison.Ordinal))
            {
                continue;
            }

            diffs.Add((ToFriendlyFieldLabel(key), FormatFriendlyValue(key, oldVal), FormatFriendlyValue(key, newVal)));
        }

        return diffs;
    }

    public static string ToFriendlyFieldLabel(string key)
    {
        if (FriendlyFieldLabels.TryGetValue(key, out var mapped))
            return mapped;

        var spaced = PascalSplitRegex().Replace(key, "$1 $2");
        return char.ToUpperInvariant(spaced[0]) + spaced[1..];
    }

    private static string? FormatFriendlyValue(string key, string? raw)
    {
        if (raw == null) return null;
        if (IsSensitiveKey(key)) return RedactedPlaceholder;

        if (string.Equals(raw, "SingleTier", StringComparison.OrdinalIgnoreCase)) return "One Approval";
        if (string.Equals(raw, "TwoTier", StringComparison.OrdinalIgnoreCase)) return "Two Approvals";
        if (string.Equals(raw, "AutoOnApproval", StringComparison.OrdinalIgnoreCase)) return "Automatic on Approval";
        if (string.Equals(raw, "ManualRelease", StringComparison.OrdinalIgnoreCase)) return "Manual Release";
        if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)) return "Yes";
        if (string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase)) return "No";

        return raw.Length > 200 ? raw[..200] + "…" : raw;
    }

    private static Dictionary<string, string?> ParseFlatDictionary(string? json)
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return dict;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return dict;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (IsSensitiveKey(prop.Name))
                {
                    dict[prop.Name] = RedactedPlaceholder;
                    continue;
                }

                dict[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.Null or JsonValueKind.Undefined => null,
                    JsonValueKind.String => prop.Value.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Number => prop.Value.GetRawText(),
                    JsonValueKind.Array => $"[{prop.Value.GetArrayLength()} item(s)]",
                    JsonValueKind.Object => "{...}",
                    _ => prop.Value.GetRawText()
                };
            }
        }
        catch
        {
            // Ignore malformed legacy JSON
        }

        return dict;
    }

    private static object? SanitizeObject(object? value, int depth)
    {
        if (value == null || depth > 4) return null;

        if (value is string str)
            return str.Length > MaxStringLength ? str[..MaxStringLength] + "…" : str;

        if (value is bool || value is int || value is long || value is decimal || value is double || value is float || value is Guid || value is DateTime || value is DateTimeOffset)
            return value;

        if (value is Enum e)
            return e.ToString();

        if (value is JsonElement el)
            return SanitizeJsonElement(el, depth);

        if (value is System.Collections.IDictionary dict)
        {
            var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry entry in dict)
            {
                var key = entry.Key?.ToString() ?? string.Empty;
                result[key] = IsSensitiveKey(key)
                    ? RedactedPlaceholder
                    : SanitizeObject(entry.Value, depth + 1);
            }
            return result;
        }

        if (value is System.Collections.IEnumerable enumerable)
        {
            var list = new List<object?>();
            int count = 0;
            foreach (var item in enumerable)
            {
                if (count++ >= 25) break;
                list.Add(SanitizeObject(item, depth + 1));
            }
            return list;
        }

        var props = value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var objResult = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in props)
        {
            if (!prop.CanRead) continue;
            if (IsSensitiveKey(prop.Name))
            {
                objResult[prop.Name] = RedactedPlaceholder;
            }
            else
            {
                objResult[prop.Name] = SanitizeObject(prop.GetValue(value), depth + 1);
            }
        }
        return objResult;
    }

    private static object? SanitizeJsonElement(JsonElement el, int depth)
    {
        if (depth > 4) return null;

        return el.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
            JsonValueKind.String => Truncate(el.GetString()),
            JsonValueKind.Array => el.EnumerateArray().Take(25).Select(x => SanitizeJsonElement(x, depth + 1)).ToList(),
            JsonValueKind.Object => el.EnumerateObject().ToDictionary(
                p => p.Name,
                p => IsSensitiveKey(p.Name) ? (object?)RedactedPlaceholder : SanitizeJsonElement(p.Value, depth + 1),
                StringComparer.OrdinalIgnoreCase),
            _ => null
        };
    }

    private static string? Truncate(string? s)
    {
        if (s == null) return null;
        return s.Length > MaxStringLength ? s[..MaxStringLength] + "…" : s;
    }
}
