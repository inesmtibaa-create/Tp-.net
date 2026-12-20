using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace aspcoreFirstApp.Migrations
{
    /// <inheritdoc />
    public partial class AddIsAvailableToMovie : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsAvailable",
                table: "Movies",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true); // les films existants restent disponibles
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsAvailable",
                table: "Movies");
        }
    }
}
