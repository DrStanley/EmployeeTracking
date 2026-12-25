using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeTracking.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Employees_Email",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_EmployeeNumber",
                table: "Employees");

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Timesheets",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "TimesheetLines",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "TimeEntries",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Shifts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ScreenReviews",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ScreenCaptureFrames",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ScreenCaptureConfigs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ScreenAnalysisJobs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PTORequests",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PTOBalances",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PayrollReports",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "PayPeriods",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "OvertimeRules",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Holidays",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Employees",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "Departments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "BreakEntries",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AuditLogs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AttendancePolicies",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AppUsageSessions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "ApprovalActions",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AgentPresences",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CompanyId",
                table: "AgentClockChallenges",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Companies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM Companies WHERE Id = 'd3a0c0de-0000-4000-8000-000000000001')
BEGIN
    INSERT INTO Companies (Id, Name, IsActive, CompanyId, CreatedAt, UpdatedAt)
    VALUES ('d3a0c0de-0000-4000-8000-000000000001', 'demo', 1, 'd3a0c0de-0000-4000-8000-000000000001', SYSUTCDATETIME(), SYSUTCDATETIME());
END

DECLARE @demo uniqueidentifier = 'd3a0c0de-0000-4000-8000-000000000001';
UPDATE Timesheets SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE TimesheetLines SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE TimeEntries SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE Shifts SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE ScreenReviews SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE ScreenCaptureFrames SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE ScreenCaptureConfigs SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE ScreenAnalysisJobs SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE RefreshTokens SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE PTORequests SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE PTOBalances SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE PayrollReports SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE PayPeriods SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE OvertimeRules SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE Notifications SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE Holidays SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE Employees SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE Departments SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE BreakEntries SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE AuditLogs SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE AttendancePolicies SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE AspNetUsers SET CompanyId = @demo WHERE CompanyId IS NULL;
UPDATE AppUsageSessions SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE ApprovalActions SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE AgentPresences SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
UPDATE AgentClockChallenges SET CompanyId = @demo WHERE CompanyId = '00000000-0000-0000-0000-000000000000';
");

            migrationBuilder.CreateIndex(
                name: "IX_Timesheets_CompanyId",
                table: "Timesheets",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TimesheetLines_CompanyId",
                table: "TimesheetLines",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TimeEntries_CompanyId",
                table: "TimeEntries",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Shifts_CompanyId",
                table: "Shifts",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ScreenReviews_CompanyId",
                table: "ScreenReviews",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ScreenCaptureFrames_CompanyId",
                table: "ScreenCaptureFrames",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ScreenCaptureConfigs_CompanyId",
                table: "ScreenCaptureConfigs",
                column: "CompanyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScreenAnalysisJobs_CompanyId",
                table: "ScreenAnalysisJobs",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_CompanyId",
                table: "RefreshTokens",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PTORequests_CompanyId",
                table: "PTORequests",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PTOBalances_CompanyId",
                table: "PTOBalances",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollReports_CompanyId",
                table: "PayrollReports",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_PayPeriods_CompanyId",
                table: "PayPeriods",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRules_CompanyId",
                table: "OvertimeRules",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CompanyId",
                table: "Notifications",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_CompanyId",
                table: "Holidays",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_CompanyId",
                table: "Employees",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_CompanyId_Email",
                table: "Employees",
                columns: new[] { "CompanyId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_CompanyId_EmployeeNumber",
                table: "Employees",
                columns: new[] { "CompanyId", "EmployeeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_CompanyId",
                table: "Departments",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_BreakEntries_CompanyId",
                table: "BreakEntries",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CompanyId",
                table: "AuditLogs",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendancePolicies_CompanyId",
                table: "AttendancePolicies",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_CompanyId",
                table: "AspNetUsers",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AppUsageSessions_CompanyId",
                table: "AppUsageSessions",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActions_CompanyId",
                table: "ApprovalActions",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AgentPresences_CompanyId",
                table: "AgentPresences",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_AgentClockChallenges_CompanyId",
                table: "AgentClockChallenges",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Companies_Name",
                table: "Companies",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Timesheets_CompanyId",
                table: "Timesheets");

            migrationBuilder.DropIndex(
                name: "IX_TimesheetLines_CompanyId",
                table: "TimesheetLines");

            migrationBuilder.DropIndex(
                name: "IX_TimeEntries_CompanyId",
                table: "TimeEntries");

            migrationBuilder.DropIndex(
                name: "IX_Shifts_CompanyId",
                table: "Shifts");

            migrationBuilder.DropIndex(
                name: "IX_ScreenReviews_CompanyId",
                table: "ScreenReviews");

            migrationBuilder.DropIndex(
                name: "IX_ScreenCaptureFrames_CompanyId",
                table: "ScreenCaptureFrames");

            migrationBuilder.DropIndex(
                name: "IX_ScreenCaptureConfigs_CompanyId",
                table: "ScreenCaptureConfigs");

            migrationBuilder.DropIndex(
                name: "IX_ScreenAnalysisJobs_CompanyId",
                table: "ScreenAnalysisJobs");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_CompanyId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_PTORequests_CompanyId",
                table: "PTORequests");

            migrationBuilder.DropIndex(
                name: "IX_PTOBalances_CompanyId",
                table: "PTOBalances");

            migrationBuilder.DropIndex(
                name: "IX_PayrollReports_CompanyId",
                table: "PayrollReports");

            migrationBuilder.DropIndex(
                name: "IX_PayPeriods_CompanyId",
                table: "PayPeriods");

            migrationBuilder.DropIndex(
                name: "IX_OvertimeRules_CompanyId",
                table: "OvertimeRules");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_CompanyId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Holidays_CompanyId",
                table: "Holidays");

            migrationBuilder.DropIndex(
                name: "IX_Employees_CompanyId",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_CompanyId_Email",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_CompanyId_EmployeeNumber",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Departments_CompanyId",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_BreakEntries_CompanyId",
                table: "BreakEntries");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_CompanyId",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AttendancePolicies_CompanyId",
                table: "AttendancePolicies");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_CompanyId",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AppUsageSessions_CompanyId",
                table: "AppUsageSessions");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalActions_CompanyId",
                table: "ApprovalActions");

            migrationBuilder.DropIndex(
                name: "IX_AgentPresences_CompanyId",
                table: "AgentPresences");

            migrationBuilder.DropIndex(
                name: "IX_AgentClockChallenges_CompanyId",
                table: "AgentClockChallenges");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Timesheets");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "TimesheetLines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "TimeEntries");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Shifts");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ScreenReviews");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ScreenCaptureFrames");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ScreenCaptureConfigs");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ScreenAnalysisJobs");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PTORequests");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PTOBalances");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PayrollReports");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "PayPeriods");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "OvertimeRules");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Holidays");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "BreakEntries");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AttendancePolicies");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AppUsageSessions");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "ApprovalActions");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AgentPresences");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                table: "AgentClockChallenges");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_Email",
                table: "Employees",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_EmployeeNumber",
                table: "Employees",
                column: "EmployeeNumber",
                unique: true);
        }
    }
}
