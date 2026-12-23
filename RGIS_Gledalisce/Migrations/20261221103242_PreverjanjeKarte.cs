using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class PreverjanjeKarte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Preklicana",
                table: "KupljeneKarte",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UporabljenaOb",
                table: "KupljeneKarte",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Preklicana",
                table: "KupljeneKarte");

            migrationBuilder.DropColumn(
                name: "UporabljenaOb",
                table: "KupljeneKarte");
        }
    }
}
