using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase3AcademicStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "SubjectMasters",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DateOfBirth",
                table: "Students",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmergencyPhone",
                table: "Students",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gender",
                table: "Students",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "StudentEnrollments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TransferReason",
                table: "StudentEnrollments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Stage",
                table: "GradeClasses",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoomNumber",
                table: "ClassSections",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "AcademicSessions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsClosed",
                table: "AcademicSessions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AcademicTerms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    WeightagePercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicTerms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcademicTerms_AcademicSessions_AcademicSessionId",
                        column: x => x.AcademicSessionId,
                        principalTable: "AcademicSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserScopeGrants_BranchId",
                table: "UserScopeGrants",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_UserScopeGrants_SchoolId",
                table: "UserScopeGrants",
                column: "SchoolId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherSubjectMappings_AcademicSessionId",
                table: "TeacherSubjectMappings",
                column: "AcademicSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicTerms_AcademicSessionId",
                table: "AcademicTerms",
                column: "AcademicSessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherSubjectMappings_AcademicSessions_AcademicSessionId",
                table: "TeacherSubjectMappings",
                column: "AcademicSessionId",
                principalTable: "AcademicSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UserScopeGrants_Branches_BranchId",
                table: "UserScopeGrants",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_UserScopeGrants_Schools_SchoolId",
                table: "UserScopeGrants",
                column: "SchoolId",
                principalTable: "Schools",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TeacherSubjectMappings_AcademicSessions_AcademicSessionId",
                table: "TeacherSubjectMappings");

            migrationBuilder.DropForeignKey(
                name: "FK_UserScopeGrants_Branches_BranchId",
                table: "UserScopeGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_UserScopeGrants_Schools_SchoolId",
                table: "UserScopeGrants");

            migrationBuilder.DropTable(
                name: "AcademicTerms");

            migrationBuilder.DropIndex(
                name: "IX_UserScopeGrants_BranchId",
                table: "UserScopeGrants");

            migrationBuilder.DropIndex(
                name: "IX_UserScopeGrants_SchoolId",
                table: "UserScopeGrants");

            migrationBuilder.DropIndex(
                name: "IX_TeacherSubjectMappings_AcademicSessionId",
                table: "TeacherSubjectMappings");

            migrationBuilder.DropColumn(
                name: "Department",
                table: "SubjectMasters");

            migrationBuilder.DropColumn(
                name: "DateOfBirth",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "EmergencyPhone",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "Gender",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "StudentEnrollments");

            migrationBuilder.DropColumn(
                name: "TransferReason",
                table: "StudentEnrollments");

            migrationBuilder.DropColumn(
                name: "Stage",
                table: "GradeClasses");

            migrationBuilder.DropColumn(
                name: "RoomNumber",
                table: "ClassSections");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "AcademicSessions");

            migrationBuilder.DropColumn(
                name: "IsClosed",
                table: "AcademicSessions");
        }
    }
}
