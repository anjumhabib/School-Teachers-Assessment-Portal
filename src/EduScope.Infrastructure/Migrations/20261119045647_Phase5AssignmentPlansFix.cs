using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase5AssignmentPlansFix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecurrenceRuleJson",
                table: "AssignmentPlans",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecurrenceRuleJson",
                table: "AssignmentPlans");
        }
    }
}
