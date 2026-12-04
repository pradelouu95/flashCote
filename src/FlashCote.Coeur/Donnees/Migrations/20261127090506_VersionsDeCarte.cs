using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlashCote.Coeur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class VersionsDeCarte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CleVersion",
                table: "Cote",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LibelleVersion",
                table: "Cote",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UrlImageVersion",
                table: "Cote",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Version",
                table: "Articles",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CleVersion",
                table: "Cote");

            migrationBuilder.DropColumn(
                name: "LibelleVersion",
                table: "Cote");

            migrationBuilder.DropColumn(
                name: "UrlImageVersion",
                table: "Cote");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Articles");
        }
    }
}
