using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlashCote.Coeur.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class RemarqueSurArticle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Remarque",
                table: "Articles",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Remarque",
                table: "Articles");
        }
    }
}
