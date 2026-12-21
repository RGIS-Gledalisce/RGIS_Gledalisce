using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class Placilo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Nakupi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UporabnikId = table.Column<int>(type: "INTEGER", nullable: true),
                    DatumNakupa = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Skupaj = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nakupi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Nakupi_Uporabniki_UporabnikId",
                        column: x => x.UporabnikId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "KupljeneKarte",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NakupId = table.Column<int>(type: "INTEGER", nullable: false),
                    TerminId = table.Column<int>(type: "INTEGER", nullable: true),
                    ImePredstave = table.Column<string>(type: "TEXT", nullable: false),
                    Zacetek = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Dvorana = table.Column<string>(type: "TEXT", nullable: false),
                    Vrsta = table.Column<int>(type: "INTEGER", nullable: false),
                    Sedez = table.Column<int>(type: "INTEGER", nullable: false),
                    VrstaKarte = table.Column<string>(type: "TEXT", nullable: false),
                    Cena = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KupljeneKarte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KupljeneKarte_Nakupi_NakupId",
                        column: x => x.NakupId,
                        principalTable: "Nakupi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_KupljeneKarte_Termini_TerminId",
                        column: x => x.TerminId,
                        principalTable: "Termini",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KupljeneKarte_NakupId",
                table: "KupljeneKarte",
                column: "NakupId");

            migrationBuilder.CreateIndex(
                name: "IX_KupljeneKarte_TerminId",
                table: "KupljeneKarte",
                column: "TerminId");

            migrationBuilder.CreateIndex(
                name: "IX_Nakupi_UporabnikId",
                table: "Nakupi",
                column: "UporabnikId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KupljeneKarte");

            migrationBuilder.DropTable(
                name: "Nakupi");
        }
    }
}
