using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class DodajVlogeInPredstave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Vloga",
                table: "Uporabniki",
                type: "TEXT",
                nullable: false,
                defaultValue: "Uporabnik");

            migrationBuilder.CreateTable(
                name: "Predstave",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ime = table.Column<string>(type: "TEXT", nullable: false),
                    Opis = table.Column<string>(type: "TEXT", nullable: false),
                    Zanr = table.Column<string>(type: "TEXT", nullable: false),
                    Reziser = table.Column<string>(type: "TEXT", nullable: false),
                    Dolzina = table.Column<int>(type: "INTEGER", nullable: false),
                    Zacetek = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Aktivna = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Predstave", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Predstave");

            migrationBuilder.DropColumn(
                name: "Vloga",
                table: "Uporabniki");
        }
    }
}
