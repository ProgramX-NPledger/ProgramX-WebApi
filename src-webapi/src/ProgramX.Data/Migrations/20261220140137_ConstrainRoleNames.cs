using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConstrainRoleNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles",
                sql: "[Name] IS NULL OR [Name] IN ('admin', 'normal')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles");
        }
    }
}
