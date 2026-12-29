using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class ScoutRequestReporting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAnonymised",
                table: "PageVisits",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "PageVisits",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceType",
                table: "PageVisits",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PageVisits_IsAnonymised_RecordedAt",
                table: "PageVisits",
                columns: new[] { "IsAnonymised", "RecordedAt" });

            // EXEC defers compilation until the new columns exist, which idempotent scripts require.
            foreach (var (column, name) in new[] { ("Source", "src"), ("SourceType", "typ") })
                migrationBuilder.Sql($"""
                    EXEC(N'UPDATE [PageVisits] SET [{column}] = (
                        SELECT TOP (1) NULLIF(LOWER(LEFT(SUBSTRING([value], 5, 4000), 100)), N'''')
                        FROM STRING_SPLIT(SUBSTRING([QueryString], 2, 16384), N''&'')
                        WHERE [value] LIKE N''{name}=%'')');
                    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PageVisits_IsAnonymised_RecordedAt",
                table: "PageVisits");

            migrationBuilder.DropColumn(
                name: "IsAnonymised",
                table: "PageVisits");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "PageVisits");

            migrationBuilder.DropColumn(
                name: "SourceType",
                table: "PageVisits");
        }
    }
}
