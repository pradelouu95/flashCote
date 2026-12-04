using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlashCote.Coeur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Articles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Jeu = table.Column<int>(type: "INTEGER", nullable: false),
                    IdentifiantCarte = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Extension = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Langue = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Etat = table.Column<int>(type: "INTEGER", nullable: false),
                    UrlImage = table.Column<string>(type: "TEXT", nullable: true),
                    Photos = table.Column<string>(type: "TEXT", nullable: false),
                    PrixConseille = table.Column<decimal>(type: "TEXT", nullable: true),
                    PrixRetenu = table.Column<decimal>(type: "TEXT", nullable: true),
                    AVerifier = table.Column<bool>(type: "INTEGER", nullable: false),
                    Titre = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Statut = table.Column<int>(type: "INTEGER", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Articles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Cote",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    Source = table.Column<int>(type: "INTEGER", nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Devise = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    PrixMarche = table.Column<decimal>(type: "TEXT", nullable: true),
                    PrixBas = table.Column<decimal>(type: "TEXT", nullable: true),
                    MiseAJourUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Retenue = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cote", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cote_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cote_ArticleId",
                table: "Cote",
                column: "ArticleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cote");

            migrationBuilder.DropTable(
                name: "Articles");
        }
    }
}
