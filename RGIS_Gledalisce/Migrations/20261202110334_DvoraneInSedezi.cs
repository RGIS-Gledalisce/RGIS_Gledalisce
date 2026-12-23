using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class DvoraneInSedezi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VrsteDvoran",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Dvorana = table.Column<string>(type: "TEXT", nullable: false),
                    StevilkaVrste = table.Column<int>(type: "INTEGER", nullable: false),
                    SteviloSedezev = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VrsteDvoran", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ZasedeniSedezi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TerminId = table.Column<int>(type: "INTEGER", nullable: false),
                    Vrsta = table.Column<int>(type: "INTEGER", nullable: false),
                    Sedez = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZasedeniSedezi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZasedeniSedezi_Termini_TerminId",
                        column: x => x.TerminId,
                        principalTable: "Termini",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "VrsteDvoran",
                columns: new[] { "Id", "Dvorana", "StevilkaVrste", "SteviloSedezev" },
                values: new object[,]
                {
                    { 1, "Velika dvorana", 1, 10 },
                    { 2, "Velika dvorana", 2, 12 },
                    { 3, "Velika dvorana", 3, 14 },
                    { 4, "Velika dvorana", 4, 14 },
                    { 5, "Velika dvorana", 5, 16 },
                    { 6, "Mala dvorana", 1, 8 },
                    { 7, "Mala dvorana", 2, 8 },
                    { 8, "Mala dvorana", 3, 10 },
                    { 9, "Mala dvorana", 4, 10 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ZasedeniSedezi_TerminId_Vrsta_Sedez",
                table: "ZasedeniSedezi",
                columns: new[] { "TerminId", "Vrsta", "Sedez" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VrsteDvoran");

            migrationBuilder.DropTable(
                name: "ZasedeniSedezi");
        }
    }
}
