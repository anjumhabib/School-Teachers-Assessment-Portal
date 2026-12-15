using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase82EvidenceSecureStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentEntityId",
                table: "FileAttachments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParentEntityType",
                table: "FileAttachments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sha256Hash",
                table: "FileAttachments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                table: "FileAttachments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StorageProvider",
                table: "FileAttachments",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "UploadedByUserId",
                table: "FileAttachments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FileAttachments_TenantId_IsDeleted_CreatedAtUtc",
                table: "FileAttachments",
                columns: new[] { "TenantId", "IsDeleted", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FileAttachments_TenantId_ParentEntityType_ParentEntityId",
                table: "FileAttachments",
                columns: new[] { "TenantId", "ParentEntityType", "ParentEntityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FileAttachments_TenantId_IsDeleted_CreatedAtUtc",
                table: "FileAttachments");

            migrationBuilder.DropIndex(
                name: "IX_FileAttachments_TenantId_ParentEntityType_ParentEntityId",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "ParentEntityId",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "ParentEntityType",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "Sha256Hash",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "StorageKey",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "StorageProvider",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "UploadedByUserId",
                table: "FileAttachments");
        }
    }
}
