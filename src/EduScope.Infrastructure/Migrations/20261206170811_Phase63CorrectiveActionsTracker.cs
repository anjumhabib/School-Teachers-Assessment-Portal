using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase63CorrectiveActionsTracker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "CorrectiveActions",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "LinkedItemReference",
                table: "CorrectiveActions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "CorrectiveActions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "CreatedByName",
                table: "CorrectiveActions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "AssignedToName",
                table: "CorrectiveActions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<Guid>(
                name: "AssessmentInstanceId",
                table: "CorrectiveActions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosureRemarks",
                table: "CorrectiveActions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CriterionId",
                table: "CorrectiveActions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExpectedOutcome",
                table: "CorrectiveActions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastReturnReason",
                table: "CorrectiveActions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "CorrectiveActions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedForVerificationAtUtc",
                table: "CorrectiveActions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAtUtc",
                table: "CorrectiveActions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByName",
                table: "CorrectiveActions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VerifiedByUserId",
                table: "CorrectiveActions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WasClosedLate",
                table: "CorrectiveActions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CorrectiveActionHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrectiveActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ActorRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    PreviousStatus = table.Column<int>(type: "int", nullable: true),
                    NewStatus = table.Column<int>(type: "int", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    EvidenceFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrectiveActionHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrectiveActionHistories_CorrectiveActions_CorrectiveActionId",
                        column: x => x.CorrectiveActionId,
                        principalTable: "CorrectiveActions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CorrectiveActionUpdates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrectiveActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AuthorRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdateType = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    EvidenceFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EvidenceFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrectiveActionUpdates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CorrectiveActionUpdates_CorrectiveActions_CorrectiveActionId",
                        column: x => x.CorrectiveActionId,
                        principalTable: "CorrectiveActions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActions_AssessmentInstanceId",
                table: "CorrectiveActions",
                column: "AssessmentInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActions_CriterionId",
                table: "CorrectiveActions",
                column: "CriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActions_TenantId_AssessmentInstanceId",
                table: "CorrectiveActions",
                columns: new[] { "TenantId", "AssessmentInstanceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActions_TenantId_AssignedToUserId_Status",
                table: "CorrectiveActions",
                columns: new[] { "TenantId", "AssignedToUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActions_TenantId_SchoolId_BranchId_Status",
                table: "CorrectiveActions",
                columns: new[] { "TenantId", "SchoolId", "BranchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActionHistories_CorrectiveActionId_OccurredAtUtc",
                table: "CorrectiveActionHistories",
                columns: new[] { "CorrectiveActionId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CorrectiveActionUpdates_CorrectiveActionId_CreatedAtUtc",
                table: "CorrectiveActionUpdates",
                columns: new[] { "CorrectiveActionId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_CorrectiveActions_AssessmentInstances_AssessmentInstanceId",
                table: "CorrectiveActions",
                column: "AssessmentInstanceId",
                principalTable: "AssessmentInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CorrectiveActions_TemplateCriteria_CriterionId",
                table: "CorrectiveActions",
                column: "CriterionId",
                principalTable: "TemplateCriteria",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CorrectiveActions_AssessmentInstances_AssessmentInstanceId",
                table: "CorrectiveActions");

            migrationBuilder.DropForeignKey(
                name: "FK_CorrectiveActions_TemplateCriteria_CriterionId",
                table: "CorrectiveActions");

            migrationBuilder.DropTable(
                name: "CorrectiveActionHistories");

            migrationBuilder.DropTable(
                name: "CorrectiveActionUpdates");

            migrationBuilder.DropIndex(
                name: "IX_CorrectiveActions_AssessmentInstanceId",
                table: "CorrectiveActions");

            migrationBuilder.DropIndex(
                name: "IX_CorrectiveActions_CriterionId",
                table: "CorrectiveActions");

            migrationBuilder.DropIndex(
                name: "IX_CorrectiveActions_TenantId_AssessmentInstanceId",
                table: "CorrectiveActions");

            migrationBuilder.DropIndex(
                name: "IX_CorrectiveActions_TenantId_AssignedToUserId_Status",
                table: "CorrectiveActions");

            migrationBuilder.DropIndex(
                name: "IX_CorrectiveActions_TenantId_SchoolId_BranchId_Status",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "AssessmentInstanceId",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "ClosureRemarks",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "CriterionId",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "ExpectedOutcome",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "LastReturnReason",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "SubmittedForVerificationAtUtc",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "VerifiedAtUtc",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "VerifiedByName",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "VerifiedByUserId",
                table: "CorrectiveActions");

            migrationBuilder.DropColumn(
                name: "WasClosedLate",
                table: "CorrectiveActions");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "CorrectiveActions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(250)",
                oldMaxLength: 250);

            migrationBuilder.AlterColumn<string>(
                name: "LinkedItemReference",
                table: "CorrectiveActions",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "CorrectiveActions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AlterColumn<string>(
                name: "CreatedByName",
                table: "CorrectiveActions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "AssignedToName",
                table: "CorrectiveActions",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);
        }
    }
}
