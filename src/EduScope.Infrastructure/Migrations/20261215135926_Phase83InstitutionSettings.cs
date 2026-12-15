using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduScope.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Phase83InstitutionSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Schools",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "Schools",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "Schools",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DefaultDueDaysOffset",
                table: "Schools",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<bool>(
                name: "EnableAcknowledgementReminders",
                table: "Schools",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableCorrectiveActionReminders",
                table: "Schools",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableDueTomorrowReminders",
                table: "Schools",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableOverdueReminders",
                table: "Schools",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "EscalationRecipientRole",
                table: "Schools",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Principal");

            migrationBuilder.AddColumn<string>(
                name: "HolidaysJson",
                table: "Schools",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LogoFileId",
                table: "Schools",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OverdueEscalationDays",
                table: "Schools",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "ReminderLeadDays",
                table: "Schools",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "Schools",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Pakistan Standard Time");

            migrationBuilder.AddColumn<string>(
                name: "WorkingDays",
                table: "Schools",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "Mon,Tue,Wed,Thu,Fri");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Address",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "DefaultDueDaysOffset",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "EnableAcknowledgementReminders",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "EnableCorrectiveActionReminders",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "EnableDueTomorrowReminders",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "EnableOverdueReminders",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "EscalationRecipientRole",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "HolidaysJson",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "LogoFileId",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "OverdueEscalationDays",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "ReminderLeadDays",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "Schools");

            migrationBuilder.DropColumn(
                name: "WorkingDays",
                table: "Schools");
        }
    }
}
