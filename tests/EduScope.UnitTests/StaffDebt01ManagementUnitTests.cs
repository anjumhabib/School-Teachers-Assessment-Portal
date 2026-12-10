using EduScope.Application.Common.Helpers;
using EduScope.Domain.Enums;
using Xunit;

namespace EduScope.UnitTests;

public class StaffDebt01ManagementUnitTests
{
    [Fact]
    public void ValidateProfileFields_RejectsInvalidNameEmailAndPhone_AndAcceptsValidValues()
    {
        var invalid = StaffManagementRules.ValidateProfileFields("A", "not-an-email", "abc$$$", requireEmail: true);
        Assert.Contains(invalid, e => e.Contains("Full name", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(invalid, e => e.Contains("valid email", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(invalid, e => e.Contains("Phone number", StringComparison.OrdinalIgnoreCase));

        var valid = StaffManagementRules.ValidateProfileFields("Ayesha Khan", "ayesha@greenfield.edu.pk", "+92 300-1234567", requireEmail: true);
        Assert.Empty(valid);
    }

    [Fact]
    public void IsAuthorizedStaffManager_AllowsOnlyManagementRoles_AndDeniesOperationalRoles()
    {
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "PlatformAdmin" }));
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "Owner" }));
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "Principal" }));
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "AcademicHead" }));
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "BranchManager" }));
        Assert.True(StaffManagementRules.IsAuthorizedStaffManager(new[] { "SchoolAdmin" }));

        Assert.False(StaffManagementRules.IsAuthorizedStaffManager(new[] { "SeniorCoordinator" }));
        Assert.False(StaffManagementRules.IsAuthorizedStaffManager(new[] { "HOD" }));
        Assert.False(StaffManagementRules.IsAuthorizedStaffManager(new[] { "Coordinator" }));
        Assert.False(StaffManagementRules.IsAuthorizedStaffManager(new[] { "Teacher" }));
        Assert.False(StaffManagementRules.IsAuthorizedStaffManager(new[] { "ManagementViewer" }));
    }

    [Fact]
    public void ValidateRoleAssignment_PreventsPrivilegedEscalation_AndSelfRoleChange()
    {
        var actorId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        // Principal cannot assign PlatformAdmin or Owner
        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, targetId, SystemRole.Teacher, SystemRole.PlatformAdmin, false));

        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, targetId, SystemRole.Teacher, SystemRole.Owner, false));

        // Principal cannot modify an existing PlatformAdmin or Owner
        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, targetId, SystemRole.Owner, SystemRole.Coordinator, false));

        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, targetId, SystemRole.Teacher, SystemRole.Coordinator, targetIsPlatformAdmin: true));

        // Principal cannot change their own account role
        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, actorId, SystemRole.Principal, SystemRole.Owner, false));

        // BranchManager cannot assign Principal or SchoolAdmin
        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "BranchManager" }, targetId, SystemRole.Teacher, SystemRole.Principal, false));

        // Principal CAN promote Teacher -> Coordinator
        StaffManagementRules.ValidateRoleAssignment(actorId, new[] { "Principal" }, targetId, SystemRole.Teacher, SystemRole.Coordinator, false);
    }

    [Fact]
    public void ValidateAccountStatusChange_EnforcesSelfDeactivation_AndLastAdministratorGuards()
    {
        var actorId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        // Self-deactivation blocked
        Assert.Throws<InvalidOperationException>(() =>
            StaffManagementRules.ValidateAccountStatusChange(actorId, new[] { "Principal" }, actorId, SystemRole.Principal, false, true, false, 2, 2));

        // Last tenant administrator blocked
        Assert.Throws<InvalidOperationException>(() =>
            StaffManagementRules.ValidateAccountStatusChange(actorId, new[] { "Owner" }, targetId, SystemRole.SchoolAdmin, false, true, false, otherActiveTenantAdminsCount: 0, otherActivePrincipalsOrOwnersCount: 1));

        // Last Principal/Owner blocked even if another SchoolAdmin exists
        Assert.Throws<InvalidOperationException>(() =>
            StaffManagementRules.ValidateAccountStatusChange(actorId, new[] { "SchoolAdmin" }, targetId, SystemRole.Principal, false, true, false, otherActiveTenantAdminsCount: 1, otherActivePrincipalsOrOwnersCount: 0));

        // Allowed when at least one other admin & principal/owner remains
        StaffManagementRules.ValidateAccountStatusChange(actorId, new[] { "Principal" }, targetId, SystemRole.Teacher, false, true, false, otherActiveTenantAdminsCount: 1, otherActivePrincipalsOrOwnersCount: 1);
    }

    [Fact]
    public void ValidatePasswordResetEligibility_BlocksInactiveAccounts_AndUnauthorizedRoles()
    {
        Assert.Throws<InvalidOperationException>(() =>
            StaffManagementRules.ValidatePasswordResetEligibility(new[] { "Principal" }, SystemRole.Teacher, false, targetIsActive: false));

        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidatePasswordResetEligibility(new[] { "Coordinator" }, SystemRole.Teacher, false, targetIsActive: true));

        Assert.Throws<UnauthorizedAccessException>(() =>
            StaffManagementRules.ValidatePasswordResetEligibility(new[] { "Principal" }, SystemRole.Owner, false, targetIsActive: true));

        StaffManagementRules.ValidatePasswordResetEligibility(new[] { "Principal" }, SystemRole.Teacher, false, targetIsActive: true);
    }

    [Fact]
    public void SerializeRedactedAuditValues_RedactsSecretsAndTokens()
    {
        var json = StaffManagementRules.SerializeRedactedAuditValues(new Dictionary<string, object?>
        {
            ["FullName"] = "Tariq Mehmood",
            ["Password"] = "MySecret123!",
            ["ResetToken"] = "CfDJ8SecretTokenValue",
            ["SecurityStamp"] = "STAMP123",
            ["PrimaryRole"] = "Coordinator"
        });

        Assert.DoesNotContain("MySecret123!", json);
        Assert.DoesNotContain("CfDJ8SecretTokenValue", json);
        Assert.DoesNotContain("STAMP123", json);
        Assert.Contains("[REDACTED]", json);
        Assert.Contains("Tariq Mehmood", json);
        Assert.Contains("Coordinator", json);
    }
}
