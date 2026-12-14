using EduScope.Application.Common.Helpers;
using Xunit;

namespace EduScope.UnitTests;

public class PrintDebtMetadataUnitTests
{
    [Fact]
    public void ExtractStudentIdentity_PrefersExplicitNameAndRoll_AndStripsRollSuffix()
    {
        var (name, roll) = AssessmentPrintMetadataHelper.ExtractStudentIdentity(
            "SampleStudent Alpha (Roll: AP-401)",
            "SampleStudent Alpha",
            "AP-401");

        Assert.Equal("SampleStudent Alpha", name);
        Assert.Equal("AP-401", roll);
    }

    [Fact]
    public void ExtractStudentIdentity_ParsesDisplayNameWhenExplicitMissing_AndNormalizesNA()
    {
        var (name1, roll1) = AssessmentPrintMetadataHelper.ExtractStudentIdentity("Zainab Tariq (Roll: 08-101)");
        Assert.Equal("Zainab Tariq", name1);
        Assert.Equal("08-101", roll1);

        var (name2, roll2) = AssessmentPrintMetadataHelper.ExtractStudentIdentity("Saad Ahmed (Roll: N/A)");
        Assert.Equal("Saad Ahmed", name2);
        Assert.Null(roll2);
    }

    [Theory]
    [InlineData("Draft", 1, 1, "Draft — Not Yet Submitted")]
    [InlineData("Submitted", 1, 1, "Submitted — Pending Supervisory Review")]
    [InlineData("Submitted", 2, 1, "Submitted — Pending Tier 1 Review")]
    [InlineData("UnderReview", 2, 2, "Under Review — Pending Tier 2 Final Approval")]
    [InlineData("Returned", 2, 1, "Returned for Revision")]
    [InlineData("Approved", 2, 2, "Approved")]
    public void FormatPrintStatusLabel_DistinguishesAllWorkflowStatesAndTiers(
        string status, int tiers, int tier, string expected)
    {
        var actual = AssessmentPrintMetadataHelper.FormatPrintStatusLabel(status, tiers, tier);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void GetPrintApprovalBanner_NeverImpliesApprovalForNonApprovedOrUnreleasedRecords()
    {
        var (isAppDraft, headDraft, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner("Draft");
        Assert.False(isAppDraft);
        Assert.Contains("NOT SUBMITTED OR APPROVED", headDraft);

        var (isAppRet, headRet, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner("Returned");
        Assert.False(isAppRet);
        Assert.Contains("NOT APPROVED", headRet);

        var (isAppUnrel, headUnrel, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner(
            "Approved", 1, 1, isTeacherObservation: true, isReleased: false);
        Assert.True(isAppUnrel);
        Assert.Contains("NOT YET RELEASED", headUnrel);

        var (isAppSub2, headSub2, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner("Submitted", 2, 1);
        Assert.False(isAppSub2);
        Assert.Contains("PENDING SUPERVISORY REVIEW", headSub2);

        var (isAppUr2, headUr2, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner("UnderReview", 2, 2);
        Assert.False(isAppUr2);
        Assert.Contains("TIER 1 COMPLETED, PENDING FINAL APPROVAL", headUr2);

        var (isAppRelTeacher, headRelTeacher, _) = AssessmentPrintMetadataHelper.GetPrintApprovalBanner(
            "Approved", 2, 2, isTeacherObservation: true, isReleased: true);
        Assert.True(isAppRelTeacher);
        Assert.Equal("OFFICIAL APPROVED RECORD", headRelTeacher);
    }

    [Fact]
    public void FormatScoreDisplay_HandlesDecimalsZeroWithoutMaxAndQualitative()
    {
        Assert.Equal("87.5% (17.5 / 20 pts)", AssessmentPrintMetadataHelper.FormatScoreDisplay(87.5m, 17.5m, 20m, true));
        Assert.Equal("0%", AssessmentPrintMetadataHelper.FormatScoreDisplay(0m, null, null, true));
        Assert.Equal("Qualitative (Unscored)", AssessmentPrintMetadataHelper.FormatScoreDisplay(null, 0m, 0m, false));
    }

    [Fact]
    public void FormatScoreDisplay_PreservesZeroAndHandlesNull()
    {
        Assert.Equal("0% (0 / 10 pts)", AssessmentPrintMetadataHelper.FormatScoreDisplay(0m, 0m, 10m, true));
        Assert.Equal("Not Yet Scored / N/A", AssessmentPrintMetadataHelper.FormatScoreDisplay(null, null, null, true));
        Assert.Equal("Qualitative (Unscored)", AssessmentPrintMetadataHelper.FormatScoreDisplay(null, null, null, false));
    }

    [Fact]
    public void FormatGradeAndSection_AvoidsDuplicateSectionSuffix()
    {
        Assert.Equal("Grade 7-A", AssessmentPrintMetadataHelper.FormatGradeAndSection("Grade 7-A", "A"));
        Assert.Equal("Grade 7 · Section B", AssessmentPrintMetadataHelper.FormatGradeAndSection("Grade 7", "B"));
        Assert.Equal("General", AssessmentPrintMetadataHelper.FormatGradeAndSection(null, null));
    }
}
