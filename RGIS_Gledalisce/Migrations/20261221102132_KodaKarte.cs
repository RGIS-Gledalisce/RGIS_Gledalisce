using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class KodaKarte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Koda",
                table: "KupljeneKarte",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            // Ze kupljene karte dobijo vsaka svojo nakljucno kodo
            migrationBuilder.Sql(
                "UPDATE KupljeneKarte SET Koda = upper(hex(randomblob(16))) WHERE Koda = '';");

            migrationBuilder.CreateIndex(
                name: "IX_KupljeneKarte_Koda",
                table: "KupljeneKarte",
                column: "Koda",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_KupljeneKarte_Koda",
                table: "KupljeneKarte");

            migrationBuilder.DropColumn(
                name: "Koda",
                table: "KupljeneKarte");
        }
    }
}
