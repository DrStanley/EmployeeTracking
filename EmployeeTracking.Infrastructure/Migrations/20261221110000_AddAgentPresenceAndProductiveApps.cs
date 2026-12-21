using EmployeeTracking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeTracking.Infrastructure.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261221110000_AddAgentPresenceAndProductiveApps")]
    public class AddAgentPresenceAndProductiveApps : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProductiveApps",
                table: "ScreenCaptureConfigs",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "EmpTrack Desktop,EmpTrack,Excel,Word,Outlook,Visual Studio,Code,chrome");

            migrationBuilder.CreateTable(
                name: "AgentPresences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Hostname = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Platform = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CurrentApp = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Idle = table.Column<bool>(type: "bit", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentPresences", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgentPresences_EmployeeId_DeviceId",
                table: "AgentPresences",
                columns: new[] { "EmployeeId", "DeviceId" },
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AgentPresences");
            migrationBuilder.DropColumn(name: "ProductiveApps", table: "ScreenCaptureConfigs");
        }
    }
}
