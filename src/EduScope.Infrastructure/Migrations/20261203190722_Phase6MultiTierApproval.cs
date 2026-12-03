using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase6MultiTierApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ApprovalMode",
                table: "Schools",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "ApprovalPolicySnapshot",
                table: "AssessmentInstances",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "CurrentApprovalTier",
                table: "AssessmentInstances",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "RequiredApprovalTiers",
                table: "AssessmentInstances",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "AssessmentApprovalHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessmentInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalTier = table.Column<int>(type: "int", nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ReviewerRole = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreviousStatus = table.Column<int>(type: "int", nullable: false),
                    NextStatus = table.Column<int>(type: "int", nullable: false),
                    PreviousTier = table.Column<int>(type: "int", nullable: false),
                    NextTier = table.Column<int>(type: "int", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentApprovalHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssessmentApprovalHistories_AssessmentInstances_AssessmentInstanceId",
                        column: x => x.AssessmentInstanceId,
                        principalTable: "AssessmentInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentApprovalHistories_AssessmentInstanceId_DecidedAtUtc",
                table: "AssessmentApprovalHistories",
                columns: new[] { "AssessmentInstanceId", "DecidedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssessmentApprovalHistories");

            migrationBuilder.DropColumn(
                name: "ApprovalMode",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "ApprovalPolicySnapshot",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "CurrentApprovalTier",
                table: "AssessmentInstances");

            migrationBuilder.DropColumn(
                name: "RequiredApprovalTiers",
                table: "AssessmentInstances");
        }
    }
}
