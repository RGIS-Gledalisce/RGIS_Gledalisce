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
    public class KosaricaTests
    {
        private static BazaContext UstvariBazo()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseSqlite("Data Source=:memory:")
                .Options;

            var baza = new BazaContext(options);
            baza.Database.OpenConnection();
            baza.Database.EnsureCreated();

            return baza;
        }

        private static T NastaviUporabnika<T>(T controller, int? uporabnikId)
            where T : ControllerBase
        {
            var identiteta = uporabnikId == null
                ? new ClaimsIdentity()
                : new ClaimsIdentity(
                    new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier,
                            uporabnikId.Value.ToString())
                    },
                    "TestAuth");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identiteta)
                }
            };

            return controller;
        }

        private static async Task<(Termin, Uporabnik, Uporabnik)> Pripravi(
            BazaContext baza)
        {
            var predstava = new Predstava
            {
                Ime = "Hamlet",
                Opis = "Testna predstava",
                Zanr = "Drama",
                Reziser = "Test",
                Dolzina = 120,
                Cena = 20m,
                Zacetek = DateTime.Now.AddDays(5),
                Aktivna = true
            };

            var prvi = new Uporabnik
            {
                Ime = "Ana",
                Priimek = "Test",
                Email = "ana@test.si",
                GesloHash = "test",
                Vloga = "Uporabnik",
                Aktiven = true
            };

            var drugi = new Uporabnik
            {
                Ime = "Bor",
                Priimek = "Test",
                Email = "bor@test.si",
                GesloHash = "test",
                Vloga = "Uporabnik",
                Aktiven = true
            };

            baza.Predstave.Add(predstava);
            baza.Uporabniki.AddRange(prvi, drugi);

            await baza.SaveChangesAsync();

            var termin = new Termin
            {
                PredstavaId = predstava.Id,
                Zacetek = DateTime.Today.AddDays(5).AddHours(19),
                Dvorana = "Velika dvorana"
            };

            baza.Termini.Add(termin);
            await baza.SaveChangesAsync();

            return (termin, prvi, drugi);
        }

        private static async Task Rezerviraj(
            BazaContext baza, int uporabnikId, int terminId,
            params (int Vrsta, int Sedez)[] sedezi)
        {
            var controller = NastaviUporabnika(
                new TerminController(baza), uporabnikId);

            var zahteva = new IzbiraSedezevZahteva
            {
                Sedezi = sedezi.Select(s => new SedezZahteva
                {
                    Vrsta = s.Vrsta,
                    Sedez = s.Sedez
                }).ToList()
            };

            var rezultat = await controller.ZacasnoRezerviraj(
                terminId, zahteva);

            Assert.AreEqual(200, Status(rezultat));
        }

        private static int Status(IActionResult rezultat)
        {
            return rezultat switch
            {
                ObjectResult o => o.StatusCode ?? 200,
                StatusCodeResult s => s.StatusCode,
                _ => throw new AssertFailedException("Nepricakovan rezultat.")
            };
        }

        private static JsonElement Podatki(IActionResult rezultat)
        {
            var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            return JsonSerializer.SerializeToElement(ok.Value!);
        }

        [TestMethod]
        public async Task Test_Kosarica_Prazna()
        {
            using var baza = UstvariBazo();
            var (_, prvi, _) = await Pripravi(baza);

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var podatki = Podatki(await controller.VrniKosarico());

            Assert.AreEqual(0, podatki.GetProperty("SteviloKart").GetInt32());
            Assert.AreEqual(0m, podatki.GetProperty("Skupaj").GetDecimal());
            Assert.IsFalse(podatki.GetProperty("PlaciloMogoce").GetBoolean());
            Assert.AreEqual("Kosarica je prazna.",
                podatki.GetProperty("Sporocilo").GetString());
        }

        [TestMethod]
        public async Task Test_Kosarica_PrikazKartInCene()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            await Rezerviraj(baza, prvi.Id, termin.Id, (1, 1), (3, 1));
            await Rezerviraj(baza, drugi.Id, termin.Id, (1, 2));

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var podatki = Podatki(await controller.VrniKosarico());
            var karte = podatki.GetProperty("Karte");

            Assert.AreEqual(2, karte.GetArrayLength());
            Assert.AreEqual(46m, podatki.GetProperty("Skupaj").GetDecimal());
            Assert.IsTrue(podatki.GetProperty("PlaciloMogoce").GetBoolean());

            Assert.AreEqual("Hamlet", karte[0].GetProperty("Ime").GetString());
            Assert.AreEqual(termin.Id, karte[0].GetProperty("TerminId").GetInt32());
            Assert.AreEqual(termin.Zacetek,
                karte[0].GetProperty("Zacetek").GetDateTime());

            Assert.AreEqual(26m, karte[0].GetProperty("Cena").GetDecimal());
            Assert.AreEqual(20m, karte[1].GetProperty("Cena").GetDecimal());
        }

        [TestMethod]
        public async Task Test_Kosarica_SpremembaVrsteKarte()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            await Rezerviraj(baza, prvi.Id, termin.Id, (1, 1), (3, 1));

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var zahteva = new VrsteKartZahteva
            {
                Sedezi = new List<KartaZahteva>
                {
                    new KartaZahteva
                    {
                        Vrsta = 1, Sedez = 1, VrstaKarte = "študentska"
                    },
                    new KartaZahteva
                    {
                        Vrsta = 3, Sedez = 1, VrstaKarte = "otroška"
                    }
                }
            };

            var podatki = Podatki(
                await controller.NastaviVrsteKart(termin.Id, zahteva));

            Assert.AreEqual(30.80m,
                podatki.GetProperty("Skupaj").GetDecimal());

            var ponovniPrikaz = Podatki(await controller.VrniKosarico());

            Assert.AreEqual(30.80m,
                ponovniPrikaz.GetProperty("Skupaj").GetDecimal());
        }

        [TestMethod]
        public async Task Test_Kosarica_OdstranitevKarte()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            await Rezerviraj(baza, prvi.Id, termin.Id, (1, 1), (3, 1));

            var rezervacija = await baza.ZacasneRezervacije
                .SingleAsync(r => r.Vrsta == 1);

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var podatki = Podatki(
                await controller.OdstraniKarto(rezervacija.Id));

            Assert.AreEqual(1, podatki.GetProperty("SteviloKart").GetInt32());
            Assert.AreEqual(20m, podatki.GetProperty("Skupaj").GetDecimal());

            await Rezerviraj(baza, drugi.Id, termin.Id, (1, 1));

            var preostala = await baza.ZacasneRezervacije
                .SingleAsync(r => r.UporabnikId == prvi.Id);

            podatki = Podatki(await controller.OdstraniKarto(preostala.Id));

            Assert.AreEqual(0, podatki.GetProperty("SteviloKart").GetInt32());
            Assert.AreEqual(0m, podatki.GetProperty("Skupaj").GetDecimal());
            Assert.IsFalse(podatki.GetProperty("PlaciloMogoce").GetBoolean());
        }

        [TestMethod]
        public async Task Test_Kosarica_TujaKarta()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            await Rezerviraj(baza, prvi.Id, termin.Id, (1, 1));

            var rezervacija = await baza.ZacasneRezervacije.SingleAsync();

            var controller = NastaviUporabnika(
                new KosaricaController(baza), drugi.Id);

            Assert.AreEqual(404,
                Status(await controller.OdstraniKarto(rezervacija.Id)));

            Assert.AreEqual(1, await baza.ZacasneRezervacije.CountAsync());
        }

        [TestMethod]
        public async Task Test_Kosarica_PoteklaRezervacija()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            baza.ZacasneRezervacije.Add(new ZacasnaRezervacija
            {
                TerminId = termin.Id,
                UporabnikId = prvi.Id,
                Vrsta = 1,
                Sedez = 1,
                PotekaOb = DateTime.Now.AddMinutes(-1)
            });

            await baza.SaveChangesAsync();

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var podatki = Podatki(await controller.VrniKosarico());

            Assert.AreEqual(0, podatki.GetProperty("SteviloKart").GetInt32());
            Assert.IsFalse(podatki.GetProperty("PlaciloMogoce").GetBoolean());
        }

        [TestMethod]
        [DataRow("GET")]
        [DataRow("PUT")]
        [DataRow("DELETE")]
        public async Task Test_Kosarica_BrezPrijave(string metoda)
        {
            using var baza = UstvariBazo();

            var controller = NastaviUporabnika(
                new KosaricaController(baza), null);

            var rezultat = metoda switch
            {
                "GET" => await controller.VrniKosarico(),
                "PUT" => await controller.NastaviVrsteKart(
                    1, new VrsteKartZahteva()),
                _ => await controller.OdstraniKarto(1)
            };

            Assert.AreEqual(401, Status(rezultat));
        }
        [TestMethod]
        [DataRow("BrezKart", 400)]
        [DataRow("NeveljavnaVrsta", 400)]
        [DataRow("PodvojenSedez", 400)]
        [DataRow("TujSedez", 409)]
        [DataRow("NeobstojeciTermin", 404)]
        [DataRow("PoteklaRezervacija", 409)]
        public async Task Test_Kosarica_NeveljavnaSprememba(
    string primer, int status)
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            await Rezerviraj(baza, prvi.Id, termin.Id, (1, 1));
            await Rezerviraj(baza, drugi.Id, termin.Id, (1, 2));

            var zahteva = new VrsteKartZahteva
            {
                Sedezi = new List<KartaZahteva>
        {
            new KartaZahteva
            {
                Vrsta = 1,
                Sedez = primer == "TujSedez" ? 2 : 1,
                VrstaKarte = primer == "NeveljavnaVrsta"
                    ? "napacna" : "študentska"
            }
        }
            };

            if (primer == "BrezKart")
            {
                zahteva.Sedezi.Clear();
            }

            if (primer == "PodvojenSedez")
            {
                zahteva.Sedezi.Add(zahteva.Sedezi[0]);
            }

            if (primer == "PoteklaRezervacija")
            {
                var rezervacija = await baza.ZacasneRezervacije
                    .SingleAsync(r => r.UporabnikId == prvi.Id);

                rezervacija.PotekaOb = DateTime.Now.AddMinutes(-1);
                await baza.SaveChangesAsync();
            }

            var controller = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            int terminId = primer == "NeobstojeciTermin" ? 99999 : termin.Id;

            var rezultat = await controller.NastaviVrsteKart(terminId, zahteva);

            Assert.AreEqual(status, Status(rezultat));

            Assert.IsTrue(await baza.ZacasneRezervacije
                .AllAsync(r => r.VrstaKarte == "redna"));
        }
    }
}