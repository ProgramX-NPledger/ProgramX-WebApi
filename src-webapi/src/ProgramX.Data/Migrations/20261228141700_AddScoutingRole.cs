using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ProgramX.Data;

#nullable disable

namespace ProgramX.Data.Migrations
{
    [DbContext(typeof(ProgramXDbContext))]
    [Migration("20261228141700_AddScoutingRole")]
    public partial class AddScoutingRole : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles",
                sql: "[Name] IS NULL OR [Name] IN ('admin', 'normal', 'scouts', 'scouting')");

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM [AspNetRoles] WHERE [Name] = 'scouting')
                BEGIN
                    INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
                    VALUES (NEWID(), 'scouting', 'SCOUTING', NEWID());
                END
                ELSE
                BEGIN
                    UPDATE [AspNetRoles]
                    SET [NormalizedName] = 'SCOUTING'
                    WHERE [Name] = 'scouting';
                END
                """);

            migrationBuilder.Sql("""
                INSERT INTO [AspNetUserRoles] ([UserId], [RoleId])
                SELECT DISTINCT ur.[UserId], r.[Id]
                FROM [AspNetUserRoles] ur
                INNER JOIN [AspNetRoles] adminRole ON adminRole.[Id] = ur.[RoleId]
                INNER JOIN [AspNetRoles] r ON r.[Name] = 'scouting'
                WHERE adminRole.[Name] = 'admin'
                  AND NOT EXISTS (
                      SELECT 1
                      FROM [AspNetUserRoles] existing
                      WHERE existing.[UserId] = ur.[UserId]
                        AND existing.[RoleId] = r.[Id]
                  );
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE ur
                FROM [AspNetUserRoles] ur
                INNER JOIN [AspNetRoles] r ON r.[Id] = ur.[RoleId]
                WHERE r.[Name] = 'scouting';

                DELETE FROM [AspNetRoles]
                WHERE [Name] = 'scouting';
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetRoles_Name",
                table: "AspNetRoles",
                sql: "[Name] IS NULL OR [Name] IN ('admin', 'normal', 'scouts')");
        }
    }
}
