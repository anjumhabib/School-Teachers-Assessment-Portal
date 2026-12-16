using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations.EduScopeDb
{
    /// <inheritdoc />
    public partial class Phase92PerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "TeacherForms",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_UserScopeGrants_Tenant_User_Active",
                table: "UserScopeGrants",
                columns: new[] { "TenantId", "UserId", "IsActive" },
                filter: "[IsDeleted] = 0")
                .Annotation("SqlServer:Include", new[] { "SchoolId", "BranchId", "EffectiveFromUtc", "EffectiveToUtc", "Role" });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherForms_Tenant_School_Branch_Status_DueDate",
                table: "TeacherForms",
                columns: new[] { "TenantId", "SchoolId", "BranchId", "Status", "DueDate" },
                filter: "[IsDeleted] = 0")
                .Annotation("SqlServer:Include", new[] { "TeacherUserId", "FormDate", "AcademicSessionId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskOccurrences_Tenant_Assignee_Status_DueDate",
                table: "TaskOccurrences",
                columns: new[] { "TenantId", "AssigneeUserId", "Status", "DueDate" },
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TaskOccurrences_Tenant_School_Branch_ScheduledDate",
                table: "TaskOccurrences",
                columns: new[] { "TenantId", "SchoolId", "BranchId", "ScheduledDate" },
                filter: "[IsDeleted] = 0")
                .Annotation("SqlServer:Include", new[] { "Status", "DueDate", "AssigneeUserId", "TargetType", "AcademicSessionId", "GradeClassId", "ClassSectionId", "SubjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentInstances_Tenant_Evaluator_Status",
                table: "AssessmentInstances",
                columns: new[] { "TenantId", "EvaluatorUserId", "Status" },
                filter: "[IsDeleted] = 0")
                .Annotation("SqlServer:Include", new[] { "TaskOccurrenceId", "SchoolId", "BranchId", "NormalizedPercentage", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentInstances_Tenant_School_Branch_Status",
                table: "AssessmentInstances",
                columns: new[] { "TenantId", "SchoolId", "BranchId", "Status" },
                filter: "[IsDeleted] = 0")
                .Annotation("SqlServer:Include", new[] { "TaskOccurrenceId", "TargetType", "TargetId", "EvaluatorUserId", "NormalizedPercentage", "IsReleased", "AcknowledgedAtUtc", "SubmittedAtUtc", "RequiredApprovalTiers", "CurrentApprovalTier", "AcademicSessionId", "ClassSectionId", "SubjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentApprovalHistories_Tenant_Decision_DecidedAtUtc",
                table: "AssessmentApprovalHistories",
                columns: new[] { "TenantId", "Decision", "NextStatus", "DecidedAtUtc" })
                .Annotation("SqlServer:Include", new[] { "AssessmentInstanceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserScopeGrants_Tenant_User_Active",
                table: "UserScopeGrants");

            migrationBuilder.DropIndex(
                name: "IX_TeacherForms_Tenant_School_Branch_Status_DueDate",
                table: "TeacherForms");

            migrationBuilder.DropIndex(
                name: "IX_TaskOccurrences_Tenant_Assignee_Status_DueDate",
                table: "TaskOccurrences");

            migrationBuilder.DropIndex(
                name: "IX_TaskOccurrences_Tenant_School_Branch_ScheduledDate",
                table: "TaskOccurrences");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentInstances_Tenant_Evaluator_Status",
                table: "AssessmentInstances");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentInstances_Tenant_School_Branch_Status",
                table: "AssessmentInstances");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentApprovalHistories_Tenant_Decision_DecidedAtUtc",
                table: "AssessmentApprovalHistories");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "TeacherForms",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
