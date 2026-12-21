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
    public class PlaciloTests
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
                Aktiven = true
            };

            var drugi = new Uporabnik
            {
                Ime = "Bor",
                Priimek = "Test",
                Email = "bor@test.si",
                GesloHash = "test",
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

        private static PlaciloZahteva VeljavnoPlacilo()
        {
            return new PlaciloZahteva
            {
                ImetnikKartice = "Testni uporabnik",
                StevilkaKartice = "4111111111111111",
                DatumVeljavnosti = DateTime.Now.AddYears(2)
                    .ToString("MM'/'yyyy"),
                Cvv = "123"
            };
        }

        private static int Status(IActionResult rezultat)
        {
            return rezultat switch
            {
                ObjectResult o => o.StatusCode ?? 200,
                StatusCodeResult s => s.StatusCode,
                _ => throw new AssertFailedException(
                    "Nepricakovan rezultat.")
            };
        }

        private static JsonElement Podatki(IActionResult rezultat)
        {
            var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            return JsonSerializer.SerializeToElement(ok.Value!);
        }

        private static async Task<int> Rezerviraj(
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

            return Status(await controller.ZacasnoRezerviraj(
                terminId, zahteva));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task Test_Placilo_Uspesno(bool oblikovanaStevilka)
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, termin.Id, (1, 1), (3, 1)));

            Assert.AreEqual(200, await Rezerviraj(
                baza, drugi.Id, termin.Id, (1, 2)));

            var kosarica = NastaviUporabnika(
                new KosaricaController(baza), prvi.Id);

            var vrste = new VrsteKartZahteva
            {
                Sedezi = new List<KartaZahteva>
                {
                    new KartaZahteva
                    {
                        Vrsta = 1,
                        Sedez = 1,
                        VrstaKarte = "študentska"
                    },
                    new KartaZahteva
                    {
                        Vrsta = 3,
                        Sedez = 1,
                        VrstaKarte = "otroška"
                    }
                }
            };

            Assert.AreEqual(200, Status(
                await kosarica.NastaviVrsteKart(termin.Id, vrste)));

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            var zahteva = VeljavnoPlacilo();

            if (oblikovanaStevilka)
            {
                zahteva.StevilkaKartice = "4111 1111 1111 1111";
                zahteva.DatumVeljavnosti =
                    DateTime.Now.ToString("MM'/'yy");
                zahteva.Cvv = "1234";
            }

            var podatki = Podatki(
                await controller.IzvediPlacilo(zahteva));

            Assert.IsTrue(podatki.GetProperty(
                "PlaciloUspesno").GetBoolean());

            Assert.IsTrue(podatki.GetProperty(
                "Simulirano").GetBoolean());

            Assert.AreEqual(30.80m,
                podatki.GetProperty("Skupaj").GetDecimal());

            Assert.AreEqual(2,
                podatki.GetProperty("SteviloKart").GetInt32());

            Assert.IsFalse(podatki.TryGetProperty(
                "StevilkaKartice", out _));

            Assert.IsFalse(podatki.TryGetProperty("Cvv", out _));

            baza.ChangeTracker.Clear();

            var nakup = await baza.Nakupi
                .Include(n => n.Karte)
                .SingleAsync();

            Assert.AreEqual<int?>(prvi.Id, nakup.UporabnikId);
            Assert.AreEqual(30.80m, nakup.Skupaj);
            Assert.AreEqual(2, nakup.Karte.Count);

            Assert.AreEqual(20.80m, nakup.Karte
                .Single(k => k.Vrsta == 1).Cena);

            Assert.AreEqual(10m, nakup.Karte
                .Single(k => k.Vrsta == 3).Cena);

            Assert.AreEqual(2,
                await baza.ZasedeniSedezi.CountAsync());

            var kupljeniTermin = await baza.Termini.FindAsync(termin.Id);

            Assert.AreEqual(2, kupljeniTermin!.ProdaneKarte);

            Assert.AreEqual(1,
                await baza.ZacasneRezervacije.CountAsync());

            Assert.AreEqual(drugi.Id,
                (await baza.ZacasneRezervacije.SingleAsync()).UporabnikId);

            var prazna = Podatki(await kosarica.VrniKosarico());

            Assert.AreEqual(0,
                prazna.GetProperty("SteviloKart").GetInt32());

            Assert.IsFalse(prazna.GetProperty(
                "PlaciloMogoce").GetBoolean());

            Assert.AreEqual(400, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));

            Assert.AreEqual(409, await Rezerviraj(
                baza, drugi.Id, termin.Id, (1, 1)));

            Assert.AreEqual(1, await baza.Nakupi.CountAsync());
        }

        [TestMethod]
        [DataRow("BrezVnosa")]
        [DataRow("BrezImetnika")]
        [DataRow("BrezStevilke")]
        [DataRow("BrezDatuma")]
        [DataRow("BrezCvv")]
        [DataRow("NapacnaStevilka")]
        [DataRow("PrekratkaStevilka")]
        [DataRow("EnakeCifre")]
        [DataRow("Crke")]
        [DataRow("PretecenDatum")]
        [DataRow("NapacenMesec")]
        [DataRow("NapacenZapisDatuma")]
        [DataRow("NapacenCvv")]
        public async Task Test_Placilo_NeveljavniPodatki(string primer)
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, termin.Id, (1, 1)));

            var zahteva = VeljavnoPlacilo();

            switch (primer)
            {
                case "BrezImetnika":
                    zahteva.ImetnikKartice = " ";
                    break;
                case "BrezStevilke":
                    zahteva.StevilkaKartice = "";
                    break;
                case "BrezDatuma":
                    zahteva.DatumVeljavnosti = null;
                    break;
                case "BrezCvv":
                    zahteva.Cvv = "";
                    break;
                case "NapacnaStevilka":
                    zahteva.StevilkaKartice = "4111111111111112";
                    break;
                case "PrekratkaStevilka":
                    zahteva.StevilkaKartice = "1234";
                    break;
                case "EnakeCifre":
                    zahteva.StevilkaKartice = "0000000000000000";
                    break;
                case "Crke":
                    zahteva.StevilkaKartice = "411111111111111A";
                    break;
                case "PretecenDatum":
                    zahteva.DatumVeljavnosti = "01/2020";
                    break;
                case "NapacenMesec":
                    zahteva.DatumVeljavnosti = "13/2099";
                    break;
                case "NapacenZapisDatuma":
                    zahteva.DatumVeljavnosti = "napacno";
                    break;
                case "NapacenCvv":
                    zahteva.Cvv = "12A";
                    break;
            }

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            var rezultat = await controller.IzvediPlacilo(
                primer == "BrezVnosa" ? null : zahteva);

            Assert.AreEqual(400, Status(rezultat));

            Assert.AreEqual(0, await baza.Nakupi.CountAsync());
            Assert.AreEqual(0, await baza.KupljeneKarte.CountAsync());
            Assert.AreEqual(0, await baza.ZasedeniSedezi.CountAsync());
            Assert.AreEqual(1, await baza.ZacasneRezervacije.CountAsync());
            Assert.AreEqual(0, termin.ProdaneKarte);
        }

        [TestMethod]
        public async Task Test_Placilo_BrezPrijave()
        {
            using var baza = UstvariBazo();

            var controller = NastaviUporabnika(
                new PlaciloController(baza), null);

            Assert.AreEqual(401, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task Test_Placilo_NeveljavenUporabnik(bool neaktiven)
        {
            using var baza = UstvariBazo();
            var (_, prvi, _) = await Pripravi(baza);

            if (neaktiven)
            {
                prvi.Aktiven = false;
                await baza.SaveChangesAsync();
            }

            var controller = NastaviUporabnika(
                new PlaciloController(baza),
                neaktiven ? prvi.Id : 99999);

            Assert.AreEqual(401, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));

            Assert.AreEqual(0, await baza.Nakupi.CountAsync());
        }

        [TestMethod]
        [DataRow("Prazna", 400)]
        [DataRow("TujaRezervacija", 400)]
        [DataRow("PoteklaRezervacija", 400)]
        [DataRow("PotekelTermin", 409)]
        [DataRow("NeaktivnaPredstava", 409)]
        [DataRow("BrezCene", 409)]
        [DataRow("NegativnaCena", 409)]
        [DataRow("RazprodanTermin", 409)]
        [DataRow("ZasedenSedez", 409)]
        [DataRow("NeveljavenSedez", 409)]
        [DataRow("NeveljavnaVrstaKarte", 409)]
        [DataRow("NeveljavnaKategorija", 409)]
        public async Task Test_Placilo_NeveljavnaKosarica(
            string primer, int pricakovaniStatus)
        {
            using var baza = UstvariBazo();
            var (termin, prvi, drugi) = await Pripravi(baza);

            if (primer != "Prazna")
            {
                Assert.AreEqual(200, await Rezerviraj(
                    baza,
                    primer == "TujaRezervacija" ? drugi.Id : prvi.Id,
                    termin.Id, (1, 1)));

                var rezervacija = await baza.ZacasneRezervacije
                    .SingleAsync();

                var predstava = await baza.Predstave.SingleAsync();

                switch (primer)
                {
                    case "PoteklaRezervacija":
                        rezervacija.PotekaOb =
                            DateTime.Now.AddMinutes(-1);
                        break;
                    case "PotekelTermin":
                        termin.Zacetek = DateTime.Now.AddDays(-1);
                        break;
                    case "NeaktivnaPredstava":
                        predstava.Aktivna = false;
                        break;
                    case "BrezCene":
                        predstava.Cena = null;
                        break;
                    case "NegativnaCena":
                        predstava.Cena = -10m;
                        break;
                    case "RazprodanTermin":
                        termin.ProdaneKarte = termin.Kapaciteta;
                        break;
                    case "ZasedenSedez":
                        baza.ZasedeniSedezi.Add(new ZasedenSedez
                        {
                            TerminId = termin.Id,
                            Vrsta = 1,
                            Sedez = 1
                        });
                        break;
                    case "NeveljavenSedez":
                        rezervacija.Sedez = 0;
                        break;
                    case "NeveljavnaVrstaKarte":
                        rezervacija.VrstaKarte = "napacna";
                        break;
                    case "NeveljavnaKategorija":
                        var vrsta = await baza.VrsteDvoran
                            .SingleAsync(v => v.Id == 1);
                        vrsta.Kategorija = "napacna";
                        break;
                }

                await baza.SaveChangesAsync();
            }

            int steviloRezervacij =
                await baza.ZacasneRezervacije.CountAsync();

            int steviloZasedenih =
                await baza.ZasedeniSedezi.CountAsync();

            int prodaneKarte = termin.ProdaneKarte;

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            Assert.AreEqual(pricakovaniStatus, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));

            baza.ChangeTracker.Clear();

            Assert.AreEqual(0, await baza.Nakupi.CountAsync());
            Assert.AreEqual(0, await baza.KupljeneKarte.CountAsync());

            Assert.AreEqual(steviloRezervacij,
                await baza.ZacasneRezervacije.CountAsync());

            Assert.AreEqual(steviloZasedenih,
                await baza.ZasedeniSedezi.CountAsync());

            Assert.AreEqual(prodaneKarte,
                (await baza.Termini.FindAsync(termin.Id))!.ProdaneKarte);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task Test_Placilo_VecTerminov(bool neveljavenTermin)
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            var drugiTermin = new Termin
            {
                PredstavaId = termin.PredstavaId,
                Zacetek = termin.Zacetek.AddDays(1),
                Dvorana = termin.Dvorana
            };

            baza.Termini.Add(drugiTermin);
            await baza.SaveChangesAsync();

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, termin.Id, (1, 1)));

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, drugiTermin.Id, (3, 1)));

            if (neveljavenTermin)
            {
                drugiTermin.Zacetek = DateTime.Now.AddDays(-1);
                await baza.SaveChangesAsync();
            }

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            var rezultat = await controller.IzvediPlacilo(
                VeljavnoPlacilo());

            if (neveljavenTermin)
            {
                Assert.AreEqual(409, Status(rezultat));
                Assert.AreEqual(0, await baza.Nakupi.CountAsync());
                Assert.AreEqual(0, await baza.KupljeneKarte.CountAsync());
                Assert.AreEqual(0, await baza.ZasedeniSedezi.CountAsync());
                Assert.AreEqual(2, await baza.ZacasneRezervacije.CountAsync());
                Assert.AreEqual(0, termin.ProdaneKarte);
                Assert.AreEqual(0, drugiTermin.ProdaneKarte);
            }
            else
            {
                var podatki = Podatki(rezultat);

                Assert.AreEqual(46m,
                    podatki.GetProperty("Skupaj").GetDecimal());

                Assert.AreEqual(1, await baza.Nakupi.CountAsync());
                Assert.AreEqual(2, await baza.KupljeneKarte.CountAsync());
                Assert.AreEqual(2, await baza.ZasedeniSedezi.CountAsync());
                Assert.AreEqual(0, await baza.ZacasneRezervacije.CountAsync());
                Assert.AreEqual(1, termin.ProdaneKarte);
                Assert.AreEqual(1, drugiTermin.ProdaneKarte);
            }
        }

        [TestMethod]
        public async Task Test_Placilo_NapakaPriShranjevanju()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, termin.Id, (1, 1)));

            await baza.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER NapakaNakupa " +
                "BEFORE INSERT ON KupljeneKarte " +
                "BEGIN SELECT RAISE(ABORT, 'Testna napaka'); END;");

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            Assert.AreEqual(409, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));

            baza.ChangeTracker.Clear();

            Assert.AreEqual(0, await baza.Nakupi.CountAsync());
            Assert.AreEqual(0, await baza.KupljeneKarte.CountAsync());
            Assert.AreEqual(0, await baza.ZasedeniSedezi.CountAsync());
            Assert.AreEqual(1, await baza.ZacasneRezervacije.CountAsync());

            Assert.AreEqual(0,
                (await baza.Termini.FindAsync(termin.Id))!.ProdaneKarte);
        }

        [TestMethod]
        public async Task Test_Placilo_OhranitevNakupaPoIzbrisu()
        {
            using var baza = UstvariBazo();
            var (termin, prvi, _) = await Pripravi(baza);

            Assert.AreEqual(200, await Rezerviraj(
                baza, prvi.Id, termin.Id, (1, 1)));

            var controller = NastaviUporabnika(
                new PlaciloController(baza), prvi.Id);

            Assert.AreEqual(200, Status(
                await controller.IzvediPlacilo(VeljavnoPlacilo())));

            baza.ChangeTracker.Clear();

            baza.Uporabniki.Remove(
                (await baza.Uporabniki.FindAsync(prvi.Id))!);

            baza.Termini.Remove(
                (await baza.Termini.FindAsync(termin.Id))!);

            await baza.SaveChangesAsync();

            baza.ChangeTracker.Clear();

            var nakup = await baza.Nakupi
                .Include(n => n.Karte)
                .SingleAsync();

            Assert.IsNull(nakup.UporabnikId);
            Assert.AreEqual(1, nakup.Karte.Count);
            Assert.IsNull(nakup.Karte[0].TerminId);
            Assert.AreEqual("Hamlet", nakup.Karte[0].ImePredstave);
            Assert.AreEqual(26m, nakup.Skupaj);
        }
    }
}