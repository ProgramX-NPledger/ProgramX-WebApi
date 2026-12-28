using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScoutScores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScoutScores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PatrolId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PatrolName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ScoreDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EnteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EnteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReasonId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ReasonName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ScoreValue = table.Column<int>(type: "int", nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Displayed = table.Column<bool>(type: "bit", nullable: false),
                    TermId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    TermName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoutScores", x => x.Id);
                    table.CheckConstraint("CK_ScoutScores_DeleteAudit", "([IsDeleted] = 0 AND [DeletedAt] IS NULL AND [DeletedByUserId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAt] IS NOT NULL AND [DeletedByUserId] IS NOT NULL)");
                    table.CheckConstraint("CK_ScoutScores_ScoreValue", "[ScoreValue] IN (-1, 1)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScoutScores_EnteredByUserId",
                table: "ScoutScores",
                column: "EnteredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ScoutScores_IsDeleted_ScoreDate",
                table: "ScoutScores",
                columns: new[] { "IsDeleted", "ScoreDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ScoutScores_TermId_IsDeleted_Displayed_ScoreDate",
                table: "ScoutScores",
                columns: new[] { "TermId", "IsDeleted", "Displayed", "ScoreDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScoutScores");
        }
    }
}
