using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase62ObservationReleaseAndFeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ObservationReleaseMode",
                table: "Schools",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgedAtUtc",
                table: "AssessmentInstances",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcknowledgedByUserId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReleased",
                table: "AssessmentInstances",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ReleasePolicySnapshot",
                table: "AssessmentInstances",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReleasedAtUtc",
                table: "AssessmentInstances",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReleasedByUserId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TeacherReflectionNotes",
                table: "AssessmentInstances",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentInstances_TenantId_TargetType_Status_IsReleased_TargetId",
                table: "AssessmentInstances",
                columns: new[] { "TenantId", "TargetType", "Status", "IsReleased", "TargetId" });

            // Deterministic historical compatibility: preserve visibility of previously approved
            // teacher observations without inventing historical release actors or timestamps.
            // Unapproved assessments and student-targeted assessments remain unreleased (IsReleased = 0).
            migrationBuilder.Sql(@"
                UPDATE [AssessmentInstances]
                SET [IsReleased] = 1
                WHERE [Status] = 4 AND [TargetType] = 1 AND [IsReleased] = 0;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AssessmentInstances_TenantId_TargetType_Status_IsReleased_TargetId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ObservationReleaseMode",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "AcknowledgedAtUtc",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "AcknowledgedByUserId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "IsReleased",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReleasePolicySnapshot",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReleasedAtUtc",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReleasedByUserId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "TeacherReflectionNotes",
                table: "AssessmentInstances");
        }
    }
}
