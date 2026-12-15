using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase91SecurityHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MalwareScanStatus",
                table: "FileAttachments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "MalwareScannerName",
                table: "FileAttachments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ScannedAtUtc",
                table: "FileAttachments",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MalwareScanStatus",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "MalwareScannerName",
                table: "FileAttachments");

            migrationBuilder.DropColumn(
                name: "ScannedAtUtc",
                table: "FileAttachments");
        }
    }
}
