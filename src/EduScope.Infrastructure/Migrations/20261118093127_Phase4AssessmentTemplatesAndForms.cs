using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase4AssessmentTemplatesAndForms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangeSummary",
                table: "TemplateVersions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TemplateVersions",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<bool>(
                name: "AllowEvidence",
                table: "TemplateCriteria",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AllowRemarks",
                table: "TemplateCriteria",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ChoiceOptionsJson",
                table: "TemplateCriteria",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinScore",
                table: "TemplateCriteria",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "RequireEvidence",
                table: "TemplateCriteria",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireRemarks",
                table: "TemplateCriteria",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ValidationRulesJson",
                table: "TemplateCriteria",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcademicSessionId",
                table: "TeacherForms",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClassSectionId",
                table: "TeacherForms",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueDate",
                table: "TeacherForms",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReportingPeriod",
                table: "TeacherForms",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "TeacherForms",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectId",
                table: "TeacherForms",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAtUtc",
                table: "TeacherForms",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TemplateId",
                table: "TeacherForms",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TemplateVersionId",
                table: "TeacherForms",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "AssessmentTemplates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "AssessmentTemplates",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "AssessmentTemplates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SchoolId",
                table: "AssessmentTemplates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TemplateType",
                table: "AssessmentTemplates",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "FileAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchoolId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OriginalFileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    RelativePath = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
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
                    table.PrimaryKey("PK_FileAttachments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TeacherFormResponses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherFormId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CriterionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NumericScore = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    StringValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsNotApplicable = table.Column<bool>(type: "bit", nullable: false),
                    NotApplicableReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AttachmentFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttachmentFileName = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherFormResponses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeacherFormResponses_TeacherForms_TeacherFormId",
                        column: x => x.TeacherFormId,
                        principalTable: "TeacherForms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeacherFormResponses_TemplateCriteria_CriterionId",
                        column: x => x.CriterionId,
                        principalTable: "TemplateCriteria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TeacherForms_TemplateVersionId",
                table: "TeacherForms",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherFormResponses_CriterionId",
                table: "TeacherFormResponses",
                column: "CriterionId");

            migrationBuilder.CreateIndex(
                name: "IX_TeacherFormResponses_TeacherFormId",
                table: "TeacherFormResponses",
                column: "TeacherFormId");

            migrationBuilder.AddForeignKey(
                name: "FK_TeacherForms_TemplateVersions_TemplateVersionId",
                table: "TeacherForms",
                column: "TemplateVersionId",
                principalTable: "TemplateVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TeacherForms_TemplateVersions_TemplateVersionId",
                table: "TeacherForms");

            migrationBuilder.DropTable(
                name: "FileAttachments");

            migrationBuilder.DropTable(
                name: "TeacherFormResponses");

            migrationBuilder.DropIndex(
                name: "IX_TeacherForms_TemplateVersionId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "ChangeSummary",
                table: "TemplateVersions");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TemplateVersions");

            migrationBuilder.DropColumn(
                name: "AllowEvidence",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "AllowRemarks",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "ChoiceOptionsJson",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "MinScore",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "RequireEvidence",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "RequireRemarks",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "ValidationRulesJson",
                table: "TemplateCriteria");

            migrationBuilder.DropColumn(
                name: "AcademicSessionId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "ClassSectionId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "DueDate",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "ReportingPeriod",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "SubmittedAtUtc",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "TemplateId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "TemplateVersionId",
                table: "TeacherForms");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "AssessmentTemplates");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "AssessmentTemplates");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "AssessmentTemplates");

            migrationBuilder.DropColumn(
                name: "SchoolId",
                table: "AssessmentTemplates");

            migrationBuilder.DropColumn(
                name: "TemplateType",
                table: "AssessmentTemplates");
        }
    }
}
