using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class PageVisitParentPortalFlag : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NavigatedToParentPortal",
                table: "PageVisits",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NavigatedToParentPortal",
                table: "PageVisits");
        }
    }
}
