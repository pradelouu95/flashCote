using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlashCote.Coeur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class ProduitsScellesQuantite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Nature",
                table: "Articles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Quantite",
                table: "Articles",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Nature",
                table: "Articles");

            migrationBuilder.DropColumn(
                name: "Quantite",
                table: "Articles");
        }
    }
}
