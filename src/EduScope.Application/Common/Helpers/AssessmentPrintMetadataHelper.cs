using System.Globalization;
using System.Text.RegularExpressions;

namespace EduScope.Application.Common.Helpers;

/// <summary>
/// Pure, deterministic formatting and identity/status normalization rules for
/// printed assessment and observation sheets (PRINT-DEBT-01 through PRINT-DEBT-04).
/// </summary>
public static partial class AssessmentPrintMetadataHelper
{
    [GeneratedRegex(@"^(?<name>.+?)\s*\(\s*Roll\s*:\s*(?<roll>[^)]*?)\s*\)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RollSuffixRegex();

    public static (string FullName, string? RollNumber) ExtractStudentIdentity(
        string? targetDisplayName,
        string? explicitStudentFullName = null,
        string? explicitRollNumber = null)
    {
        var cleanExplicitRoll = NormalizeRollNumber(explicitRollNumber);
        if (!string.IsNullOrWhiteSpace(explicitStudentFullName))
        {
            var trimmedName = explicitStudentFullName.Trim();
            if (cleanExplicitRoll != null)
            {
                return (trimmedName, cleanExplicitRoll);
            }

            // Fall back to parsing roll from display name if student record had none
            var (_, parsedRoll) = ParseDisplayName(targetDisplayName);
            return (trimmedName, parsedRoll);
        }

        var (parsedName, fallbackRoll) = ParseDisplayName(targetDisplayName);
        return (parsedName, cleanExplicitRoll ?? fallbackRoll);
    }

    private static (string Name, string? Roll) ParseDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            return ("—", null);
        }

        var trimmed = displayName.Trim();
        var match = RollSuffixRegex().Match(trimmed);
        if (!match.Success)
        {
            return (trimmed, null);
        }

        var name = match.Groups["name"].Value.Trim();
        var roll = NormalizeRollNumber(match.Groups["roll"].Value);
        return (string.IsNullOrWhiteSpace(name) ? trimmed : name, roll);
    }

    public static string? NormalizeRollNumber(string? rollNumber)
    {
        if (string.IsNullOrWhiteSpace(rollNumber))
        {
            return null;
        }

        var trimmed = rollNumber.Trim();
        if (string.Equals(trimmed, "N/A", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "NA", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "-", StringComparison.Ordinal) ||
            string.Equals(trimmed, "—", StringComparison.Ordinal))
        {
            return null;
        }

        return trimmed;
    }

    public static string FormatGradeAndSection(string? gradeName, string? sectionName)
    {
        var g = string.IsNullOrWhiteSpace(gradeName) ? null : gradeName.Trim();
        var s = string.IsNullOrWhiteSpace(sectionName) ? null : sectionName.Trim();

        if (g == null && s == null)
        {
            return "General";
        }

        if (g != null && s != null)
        {
            // Avoid duplicating section if gradeName already embeds it (e.g., "Grade 7-A" with section "A")
            if (g.EndsWith($"-{s}", StringComparison.OrdinalIgnoreCase) ||
                g.EndsWith($" {s}", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(g, s, StringComparison.OrdinalIgnoreCase))
            {
                return g;
            }

            return $"{g} · Section {s}";
        }

        return g ?? $"Section {s}";
    }

    public static string FormatPrintStatusLabel(
        string? status,
        int requiredApprovalTiers = 1,
        int currentApprovalTier = 1,
        string? approvalStatusLabel = null)
    {
        var normalized = status?.Trim() ?? "Draft";

        if (string.Equals(normalized, "Approved", StringComparison.OrdinalIgnoreCase))
        {
            return "Approved";
        }

        if (string.Equals(normalized, "Returned", StringComparison.OrdinalIgnoreCase))
        {
            return "Returned for Revision";
        }

        if (string.Equals(normalized, "UnderReview", StringComparison.OrdinalIgnoreCase))
        {
            return requiredApprovalTiers >= 2
                ? "Under Review — Pending Tier 2 Final Approval"
                : "Under Supervisory Review";
        }

        if (string.Equals(normalized, "Submitted", StringComparison.OrdinalIgnoreCase))
        {
            if (requiredApprovalTiers >= 2)
            {
                return currentApprovalTier >= 2
                    ? "Under Review — Pending Tier 2 Final Approval"
                    : "Submitted — Pending Tier 1 Review";
            }

            return "Submitted — Pending Supervisory Review";
        }

        if (string.Equals(normalized, "InProgress", StringComparison.OrdinalIgnoreCase))
        {
            return "Draft (In Progress)";
        }

        if (string.Equals(normalized, "Draft", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(normalized, "Scheduled", StringComparison.OrdinalIgnoreCase))
        {
            return "Draft — Not Yet Submitted";
        }

        return !string.IsNullOrWhiteSpace(approvalStatusLabel) ? approvalStatusLabel.Trim() : normalized;
    }

    public static (bool IsApproved, string BannerHeading, string BannerDetail) GetPrintApprovalBanner(
        string? status,
        int requiredApprovalTiers = 1,
        int currentApprovalTier = 1,
        bool isTeacherObservation = false,
        bool isReleased = true)
    {
        var normalized = status?.Trim() ?? "Draft";

        if (string.Equals(normalized, "Approved", StringComparison.OrdinalIgnoreCase))
        {
            if (isTeacherObservation && !isReleased)
            {
                return (
                    true,
                    "APPROVED — CONFIDENTIAL SUPERVISORY COPY (NOT YET RELEASED TO TEACHER)",
                    "This observation is approved internally and awaiting authorized release to the observed teacher.");
            }

            return (
                true,
                "OFFICIAL APPROVED RECORD",
                "This assessment has completed supervisory approval and represents the finalized record.");
        }

        if (string.Equals(normalized, "Returned", StringComparison.OrdinalIgnoreCase))
        {
            return (
                false,
                "RETURNED FOR REVISION — NOT APPROVED",
                "This assessment was returned for correction and is not an approved record.");
        }

        if (string.Equals(normalized, "UnderReview", StringComparison.OrdinalIgnoreCase) ||
            (string.Equals(normalized, "Submitted", StringComparison.OrdinalIgnoreCase) && requiredApprovalTiers >= 2 && currentApprovalTier >= 2))
        {
            return (
                false,
                "UNDER REVIEW — TIER 1 COMPLETED, PENDING FINAL APPROVAL (NOT APPROVED)",
                "Tier 1 review is complete, but final Tier 2 approval has not yet been granted.");
        }

        if (string.Equals(normalized, "Submitted", StringComparison.OrdinalIgnoreCase))
        {
            var tierNote = requiredApprovalTiers >= 2
                ? "This submission is awaiting Tier 1 and Tier 2 supervisory review."
                : "This submission is awaiting supervisory review and has not yet been approved.";
            return (
                false,
                "SUBMITTED — PENDING SUPERVISORY REVIEW (NOT YET APPROVED)",
                tierNote);
        }

        return (
            false,
            "PROVISIONAL DRAFT — NOT SUBMITTED OR APPROVED",
            "This working draft has not been submitted or approved and must not be treated as a finalized school record.");
    }

    public static string FormatScoreDisplay(
        decimal? normalizedPercentage,
        decimal? rawScoreEarned = null,
        decimal? maxScorePossible = null,
        bool hasScoredCriteria = true)
    {
        if (normalizedPercentage.HasValue)
        {
            var pctText = $"{normalizedPercentage.Value.ToString("0.##", CultureInfo.InvariantCulture)}%";
            if (rawScoreEarned.HasValue && maxScorePossible.HasValue && maxScorePossible.Value > 0m)
            {
                var earnedText = rawScoreEarned.Value.ToString("0.##", CultureInfo.InvariantCulture);
                var maxText = maxScorePossible.Value.ToString("0.##", CultureInfo.InvariantCulture);
                return $"{pctText} ({earnedText} / {maxText} pts)";
            }

            return pctText;
        }

        return hasScoredCriteria ? "Not Yet Scored / N/A" : "Qualitative (Unscored)";
    }
}
