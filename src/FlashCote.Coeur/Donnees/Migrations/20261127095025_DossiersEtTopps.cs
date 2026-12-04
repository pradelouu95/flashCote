using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlashCote.Coeur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class DossiersEtTopps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DossierId",
                table: "Articles",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Dossiers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Jeu = table.Column<int>(type: "INTEGER", nullable: false),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dossiers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Articles_DossierId",
                table: "Articles",
                column: "DossierId");

            migrationBuilder.AddForeignKey(
                name: "FK_Articles_Dossiers_DossierId",
                table: "Articles",
                column: "DossierId",
                principalTable: "Dossiers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Articles_Dossiers_DossierId",
                table: "Articles");

            migrationBuilder.DropTable(
                name: "Dossiers");

            migrationBuilder.DropIndex(
                name: "IX_Articles_DossierId",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "DossierId",
                table: "Articles");
        }
    }
}
