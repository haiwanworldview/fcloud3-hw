using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FCloud3.DbContexts.Migrations.SqliteMigrations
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
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GroupMessageId = table.Column<int>(type: "INTEGER", nullable: false),
                    AttachmentType = table.Column<byte>(type: "INTEGER", nullable: false),
                    StorePathName = table.Column<string>(type: "TEXT", maxLength: 96, nullable: true),
                    DisplayName = table.Column<string>(type: "TEXT", maxLength: 96, nullable: true),
                    ByteCount = table.Column<int>(type: "INTEGER", nullable: false),
                    MimeType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    QuoteType = table.Column<byte>(type: "INTEGER", nullable: false),
                    QuoteTargetId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatorUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Created = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Updated = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Deleted = table.Column<bool>(type: "INTEGER", nullable: false)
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
