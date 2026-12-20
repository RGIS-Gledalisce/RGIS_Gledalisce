using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Zahteve;
using RGIS_Gledalisce.Utils;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class NastavljanjeCenTests
    {
        [TestMethod]
        [DataRow("VIP", 1000, 1300)]
        [DataRow("Parter", 1000, 1000)]
        [DataRow("Balkon", 1000, 850)]
        [DataRow("Balkon", 1010, 859)]
        [DataRow("VIP", 0, 0)]
        public void Test_CenaSedeza(string kategorija, int osnovnaVCentih, int rezultatVCentih)
        {
            var cena = Cenik.CenaSedeza(osnovnaVCentih / 100m, kategorija);
            Assert.AreEqual<decimal?>(rezultatVCentih / 100m, cena);
        }

        [TestMethod]
        public void Test_PredstavaBrezCene()
        {
            Assert.IsNull(Cenik.CenaSedeza(null, "VIP"));
        }

        [TestMethod]
        public void Test_NeznanaKategorija()
        {
            Assert.ThrowsExactly<ArgumentException>(() => Cenik.CenaSedeza(10m, "Neznana"));
        }

        [TestMethod]
        public async Task Test_UrejanjeCeneInOhranitevObIzpustu()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            using var baza = new BazaContext(options);
            var controller = new PredstavaController(baza);
            var vnos = new PredstavaZahteva
            {
                Ime = "Hamlet", Zanr = "Drama", Dolzina = 90, Zacetek = DateTime.Today, Cena = 12.50m
            };
            await controller.DodajPredstavo(vnos);
            var predstava = await baza.Predstave.AsNoTracking().SingleAsync();
            Assert.AreEqual<decimal?>(12.50m, predstava.Cena);

            vnos.Cena = 0m;
            await controller.UrediPredstavo(predstava.Id, vnos);
            vnos.Cena = null;
            vnos.Ime = "Hamlet – premiera";
            await controller.UrediPredstavo(predstava.Id, vnos);
            var urejena = await baza.Predstave.AsNoTracking().SingleAsync();
            Assert.AreEqual(vnos.Ime, urejena.Ime);
            Assert.AreEqual<decimal?>(0m, urejena.Cena);
        }

        [TestMethod]
        public async Task Test_MigracijaOhraniPredstavoInDodaKategorije()
        {
            await using var povezava = new SqliteConnection("Data Source=:memory:");
            await povezava.OpenAsync();
            var options = new DbContextOptionsBuilder<BazaContext>().UseSqlite(povezava).Options;
            await using var baza = new BazaContext(options);
            await baza.GetService<IMigrator>().MigrateAsync("20261214204210_DodajAktivnostUporabnika");
            await baza.Database.ExecuteSqlRawAsync("""
                INSERT INTO Predstave (Ime, Opis, Zanr, Reziser, Dolzina, Zacetek, Aktivna)
                VALUES ('Hamlet', '', 'Drama', '', 90, '2026-12-15 19:30:00', 1)
                """);

            await baza.Database.MigrateAsync("20261220113033_NastavljanjeCen");
            var predstava = await baza.Predstave.SingleAsync();
            Assert.AreEqual("Hamlet", predstava.Ime);
            Assert.IsNull(predstava.Cena);
            var vrste = await baza.VrsteDvoran.OrderBy(v => v.Id).Select(v => v.Kategorija).ToArrayAsync();
            CollectionAssert.AreEqual(new[] { "VIP", "VIP", "Parter", "Parter", "Balkon",
                "VIP", "Parter", "Parter", "Parter" }, vrste);
        }
    }
}
