using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScoutMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScoutMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Heading = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", maxLength: 10000, nullable: false),
                    Author = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PostedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EnteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoutMessages", x => x.Id);
                    table.CheckConstraint("CK_ScoutMessages_DeleteAudit", "([IsDeleted] = 0 AND [DeletedAt] IS NULL AND [DeletedByUserId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAt] IS NOT NULL AND [DeletedByUserId] IS NOT NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScoutMessages_IsDeleted_ExpiresAt",
                table: "ScoutMessages",
                columns: new[] { "IsDeleted", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ScoutMessages_IsDeleted_PostedAt",
                table: "ScoutMessages",
                columns: new[] { "IsDeleted", "PostedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScoutMessages");
        }
    }
}
