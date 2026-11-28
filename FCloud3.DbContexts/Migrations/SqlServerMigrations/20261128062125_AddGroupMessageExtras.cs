using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FCloud3.DbContexts.Migrations.SqlServerMigrations
{
    /// <inheritdoc />
    public partial class AddGroupMessageExtras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GroupMessageExtras",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    GroupMessageId = table.Column<int>(type: "int", nullable: false),
                    AttachmentType = table.Column<byte>(type: "tinyint", nullable: false),
                    StorePathName = table.Column<string>(type: "nvarchar(96)", maxLength: 96, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(96)", maxLength: 96, nullable: true),
                    ByteCount = table.Column<int>(type: "int", nullable: false),
                    MimeType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    QuoteType = table.Column<byte>(type: "tinyint", nullable: false),
                    QuoteTargetId = table.Column<int>(type: "int", nullable: false),
                    CreatorUserId = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Updated = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Deleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroupMessageExtras", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GroupMessageExtras_GroupMessageId",
                table: "GroupMessageExtras",
                column: "GroupMessageId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GroupMessageExtras");
        }
    }
}
