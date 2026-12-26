using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProgramX.Data.Migrations
{
    /// <inheritdoc />
    public partial class OsmPublicCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OsmCacheGenerations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Token = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OsmCacheGenerations", x => x.Id);
                    table.UniqueConstraint("AK_OsmCacheGenerations_Token", x => x.Token);
                });

            migrationBuilder.CreateTable(
                name: "OsmCacheEntries",
                columns: table => new
                {
                    Key = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    Generation = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StoredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Json = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OsmCacheEntries", x => x.Key);
                    table.ForeignKey(
                        name: "FK_OsmCacheEntries_OsmCacheGenerations_Generation",
                        column: x => x.Generation,
                        principalTable: "OsmCacheGenerations",
                        principalColumn: "Token",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "OsmCacheGenerations",
                columns: new[] { "Id", "Token" },
                values: new object[] { 1, new Guid("2f84199f-7d25-4334-a84d-2ac0c9622e01") });

            migrationBuilder.CreateIndex(
                name: "IX_OsmCacheEntries_Generation",
                table: "OsmCacheEntries",
                column: "Generation");

            migrationBuilder.CreateIndex(
                name: "IX_OsmCacheEntries_StoredAt",
                table: "OsmCacheEntries",
                column: "StoredAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OsmCacheEntries");

            migrationBuilder.DropTable(
                name: "OsmCacheGenerations");
        }
    }
}
