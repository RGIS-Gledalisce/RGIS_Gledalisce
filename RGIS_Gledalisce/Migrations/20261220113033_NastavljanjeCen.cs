using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RGIS_Gledalisce.Migrations
{
    /// <inheritdoc />
    public partial class NastavljanjeCen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kategorija",
                table: "VrsteDvoran",
                type: "TEXT",
                nullable: false,
                defaultValue: "Parter");

            migrationBuilder.AddColumn<decimal>(
                name: "Cena",
                table: "Predstave",
                type: "TEXT",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 1,
                column: "Kategorija",
                value: "VIP");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 2,
                column: "Kategorija",
                value: "VIP");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 3,
                column: "Kategorija",
                value: "Parter");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 4,
                column: "Kategorija",
                value: "Parter");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 5,
                column: "Kategorija",
                value: "Balkon");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 6,
                column: "Kategorija",
                value: "VIP");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 7,
                column: "Kategorija",
                value: "Parter");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 8,
                column: "Kategorija",
                value: "Parter");

            migrationBuilder.UpdateData(
                table: "VrsteDvoran",
                keyColumn: "Id",
                keyValue: 9,
                column: "Kategorija",
                value: "Parter");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kategorija",
                table: "VrsteDvoran");

            migrationBuilder.DropColumn(
                name: "Cena",
                table: "Predstave");
        }
    }
}
