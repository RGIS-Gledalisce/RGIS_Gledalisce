using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class ZacasneRezervacije : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ZacasneRezervacije",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TerminId = table.Column<int>(type: "INTEGER", nullable: false),
                    UporabnikId = table.Column<int>(type: "INTEGER", nullable: false),
                    Vrsta = table.Column<int>(type: "INTEGER", nullable: false),
                    Sedez = table.Column<int>(type: "INTEGER", nullable: false),
                    PotekaOb = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZacasneRezervacije", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZacasneRezervacije_Termini_TerminId",
                        column: x => x.TerminId,
                        principalTable: "Termini",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ZacasneRezervacije_Uporabniki_UporabnikId",
                        column: x => x.UporabnikId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ZacasneRezervacije_TerminId_Vrsta_Sedez",
                table: "ZacasneRezervacije",
                columns: new[] { "TerminId", "Vrsta", "Sedez" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ZacasneRezervacije_UporabnikId",
                table: "ZacasneRezervacije",
                column: "UporabnikId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ZacasneRezervacije");
        }
    }
}
