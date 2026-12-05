using FCloud3.DbContexts.DbSpecific;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FCloud3.DbContexts.Migrations.SqlServerMigrations
{
    /// <summary>
    /// 通知表新增 Silent 标记，用于免打扰群聊的静默未读计数
    /// </summary>
    [DbContext(typeof(FCloudSqlServerContext))]
    [Migration("20261205153010_AddNotificationSilent")]
    public class AddNotificationSilent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Silent",
                table: "Notifications",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Silent",
                table: "Notifications");
        }
    }
}
