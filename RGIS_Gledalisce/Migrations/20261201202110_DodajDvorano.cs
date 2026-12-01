using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class DodajDvorano : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dvorana",
                table: "Termini",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Dvorana",
                table: "Termini");
        }
    }
}
