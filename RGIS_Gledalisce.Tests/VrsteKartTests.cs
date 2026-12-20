using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class VrsteKartTests
    {
        private BazaContext baza = null!;
        private TerminController controller = null!;

        [TestInitialize]
        public void Pripravi()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            baza = new BazaContext(options);
            baza.Database.EnsureCreated();
            baza.Predstave.Add(new Predstava { Id = 1, Cena = 10m });
            baza.Termini.Add(new Termin
            {
                Id = 1, PredstavaId = 1, Dvorana = "Velika dvorana", Zacetek = DateTime.Now.AddDays(1)
            });
            baza.SaveChanges();
            var http = new DefaultHttpContext();
            http.User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, "1") }, "Test"));
            controller = new TerminController(baza)
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
        }

        [TestCleanup]
        public void Pocisti() => baza.Dispose();

        private static KartaZahteva Karta(int vrsta, int sedez, string? tip = null)
            => new KartaZahteva { Vrsta = vrsta, Sedez = sedez, VrstaKarte = tip };

        private async Task<JsonElement> Izracun(params KartaZahteva[] karte)
        {
            var rezultat = await controller.IzracunajKarte(1, new VrsteKartZahteva { Sedezi = karte.ToList() });
            var odgovor = Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            return JsonSerializer.SerializeToElement(odgovor.Value);
        }

        [TestMethod]
        public async Task Test_RazlicneKarteInMenjavaVrste()
        {
            var prva = Karta(1, 1);
            var ostale = new[] { Karta(3, 2, "otroška"), Karta(5, 3, "študentska"), Karta(2, 4, "upokojenska") };
            var rezultat = await Izracun(prva, ostale[0], ostale[1], ostale[2]);
            var karte = rezultat.GetProperty("Karte");
            Assert.AreEqual("redna", karte[0].GetProperty("VrstaKarte").GetString());
            Assert.IsNull(karte[0].GetProperty("Pogoj").GetString());
            Assert.AreEqual(13m, karte[0].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(5m, karte[1].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(6.80m, karte[2].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(10.40m, karte[3].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(35.20m, rezultat.GetProperty("Skupaj").GetDecimal());

            prva.VrstaKarte = " Otroška ";
            var nov = await Izracun(prva, ostale[0], ostale[1], ostale[2]);
            Assert.AreEqual(6.50m, nov.GetProperty("Karte")[0].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(28.70m, nov.GetProperty("Skupaj").GetDecimal());
            Assert.AreEqual(0, baza.ZacasneRezervacije.Count());
        }

        [TestMethod]
        public async Task Test_ZaokroziVsakoKartoPredSestevanjem()
        {
            baza.Predstave.Single().Cena = 10.10m;
            await baza.SaveChangesAsync();
            var rezultat = await Izracun(Karta(5, 1, "otroška"), Karta(5, 2, "otroška"));
            Assert.AreEqual(4.30m, rezultat.GetProperty("Karte")[0].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(8.60m, rezultat.GetProperty("Skupaj").GetDecimal());
        }

        [TestMethod]
        public async Task Test_NeveljavnaIzbira()
        {
            var vnos = new VrsteKartZahteva();
            Assert.IsInstanceOfType<NotFoundObjectResult>(await controller.IzracunajKarte(99, vnos));
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
            vnos.Sedezi = null!;
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
            vnos.Sedezi = [null!];
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
            vnos.Sedezi = [Karta(1, 1), Karta(1, 1, "otroška")];
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
            vnos.Sedezi = [Karta(1, 1, "neznana")];
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
        }

        [TestMethod]
        public async Task Test_ManjkajocaCenaInBrezplacnaPredstava()
        {
            var predstava = baza.Predstave.Single();
            predstava.Cena = null;
            await baza.SaveChangesAsync();
            var vnos = new VrsteKartZahteva { Sedezi = [Karta(1, 1)] };
            Assert.IsInstanceOfType<BadRequestObjectResult>(await controller.IzracunajKarte(1, vnos));
            predstava.Cena = 0m;
            await baza.SaveChangesAsync();
            Assert.AreEqual(0m, (await Izracun(Karta(1, 1))).GetProperty("Skupaj").GetDecimal());
        }

        [TestMethod]
        public async Task Test_ZasedeniInRezerviraniSedezi()
        {
            var potek = DateTime.Now.AddMinutes(5);
            baza.ZasedeniSedezi.Add(new ZasedenSedez { TerminId = 1, Vrsta = 1, Sedez = 1 });
            baza.ZacasneRezervacije.AddRange(
                new ZacasnaRezervacija { TerminId = 1, Vrsta = 1, Sedez = 2, UporabnikId = 2, PotekaOb = potek },
                new ZacasnaRezervacija { TerminId = 1, Vrsta = 1, Sedez = 3, UporabnikId = 1, PotekaOb = potek });
            await baza.SaveChangesAsync();
            var vnos = new VrsteKartZahteva { Sedezi = [Karta(1, 1)] };
            Assert.IsInstanceOfType<ConflictObjectResult>(await controller.IzracunajKarte(1, vnos));
            vnos.Sedezi = [Karta(1, 2)];
            Assert.IsInstanceOfType<ConflictObjectResult>(await controller.IzracunajKarte(1, vnos));
            var rezultat = await Izracun(Karta(1, 3, "študentska"));
            Assert.AreEqual(10.40m, rezultat.GetProperty("Skupaj").GetDecimal());
            Assert.AreEqual(potek, baza.ZacasneRezervacije.AsNoTracking().Single(r => r.UporabnikId == 1).PotekaOb);
        }
    }
}
