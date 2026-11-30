using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5CoordinatorAssignmentsAndExecution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AcademicSessionId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClassSectionId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionMode",
                table: "TaskOccurrences",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "GradeClassId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "TaskOccurrences",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupervisorUserId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetId",
                table: "TaskOccurrences",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicSessionId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClassSectionId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionMode",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "GradeClassId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Instructions",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastOccurrenceDate",
                table: "AssignmentPlans",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextOccurrenceDate",
                table: "AssignmentPlans",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupervisorUserId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetTeacherUserId",
                table: "AssignmentPlans",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Title",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "AttachmentFileId",
                table: "AssessmentResponses",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentFileName",
                table: "AssessmentResponses",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicSessionId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClassSectionId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnReason",
                table: "AssessmentInstances",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewRemarks",
                table: "AssessmentInstances",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAtUtc",
                table: "AssessmentInstances",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectId",
                table: "AssessmentInstances",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcademicSessionId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "ClassSectionId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "ExecutionMode",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "GradeClassId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "SupervisorUserId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "TargetId",
                table: "TaskOccurrences");

            migrationBuilder.DropColumn(
                name: "AcademicSessionId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "ClassSectionId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "ExecutionMode",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "GradeClassId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "Instructions",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "LastOccurrenceDate",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "NextOccurrenceDate",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "SupervisorUserId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "TargetTeacherUserId",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "Title",
                table: "AssignmentPlans");

            migrationBuilder.DropColumn(
                name: "AttachmentFileId",
                table: "AssessmentResponses");

            migrationBuilder.DropColumn(
                name: "AttachmentFileName",
                table: "AssessmentResponses");

            migrationBuilder.DropColumn(
                name: "AcademicSessionId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ClassSectionId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReturnReason",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReviewRemarks",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "AssessmentInstances");
        }
    }
}
