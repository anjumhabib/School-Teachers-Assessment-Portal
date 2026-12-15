using System.Text.Json;
using EduScope.Application.Common.Helpers;

namespace EduScope.UnitTests;

public class AuditRedactionPolicyTests
{
    [Fact]
    public void SerializeSafe_RedactsSensitiveKeys_InDictionaryAndNestedObjects()
    {
        var payload = new
        {
            Email = "nadia@greenfield.edu.pk",
            Password = "SuperSecretPassword123!",
            ResetToken = "abc-reset-token-xyz",
            ApiKey = "sk-live-12345",
            ConnectionString = "Server=localhost;Password=123;",
            TeacherReflectionNotes = "Private teacher reflection",
            Nested = new
            {
                SecurityStamp = "stamp-999",
                SafeField = "VisibleValue"
            }
        };

        var json = AuditRedactionPolicy.SerializeSafe(payload);
        Assert.NotNull(json);
        Assert.DoesNotContain("SuperSecretPassword123!", json);
        Assert.DoesNotContain("abc-reset-token-xyz", json);
        Assert.DoesNotContain("sk-live-12345", json);
        Assert.DoesNotContain("Server=localhost", json);
        Assert.DoesNotContain("Private teacher reflection", json);
        Assert.DoesNotContain("stamp-999", json);
        Assert.Contains("nadia@greenfield.edu.pk", json);
        Assert.Contains("VisibleValue", json);
        Assert.Contains("[REDACTED]", json);
    }

    [Fact]
    public void SanitizeJsonForStorageOrDisplay_RedactsLegacyJsonSecrets()
    {
        var raw = "{\"userEmail\":\"test@school.pk\",\"passwordHash\":\"AQAAAA==\",\"cookie\":\"sid=xyz\",\"role\":\"Principal\"}";
        var sanitized = AuditRedactionPolicy.SanitizeJsonForStorageOrDisplay(raw);

        Assert.NotNull(sanitized);
        Assert.DoesNotContain("AQAAAA==", sanitized);
        Assert.DoesNotContain("sid=xyz", sanitized);
        Assert.Contains("Principal", sanitized);
        Assert.Contains("[REDACTED]", sanitized);
    }

    [Fact]
    public void ExtractFriendlyDiffs_FormatsEducatorFriendlyLabelsAndValues_AndSkipsUnchanged()
    {
        var oldJson = JsonSerializer.Serialize(new
        {
            ApprovalMode = "SingleTier",
            Name = "Greenfield School",
            Password = "old"
        });
        var newJson = JsonSerializer.Serialize(new
        {
            ApprovalMode = "TwoTier",
            Name = "Greenfield School",
            Password = "new"
        });

        var diffs = AuditRedactionPolicy.ExtractFriendlyDiffs(oldJson, newJson);

        Assert.Contains(diffs, d => d.FieldLabel == "Approval Rules" && d.PreviousValue == "One Approval" && d.NewValue == "Two Approvals");
        Assert.DoesNotContain(diffs, d => d.FieldLabel == "Name"); // unchanged skipped
        Assert.Contains(diffs, d => d.FieldLabel == "Password" && d.PreviousValue == "[REDACTED]" && d.NewValue == "[REDACTED]");
    }
}
