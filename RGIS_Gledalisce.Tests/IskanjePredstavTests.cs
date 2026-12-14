using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class IskanjePredstavTests
    {
        [TestMethod]
        [DataRow("Hamlet", 2)]
        [DataRow("Ham", 2)]
        [DataRow("hAmLeT", 2)]
        [DataRow("", 3)]
        [DataRow("   ", 3)]
        [DataRow(null, 3)]
        public async Task Test_IskanjePredstav(string? naslov, int stevilo)
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            baza.Predstave.AddRange(
                new Predstava { Ime = "Hamlet" },
                new Predstava { Ime = "Hamletova zgodba" },
                new Predstava { Ime = "Odiseja" }
            );

            await baza.SaveChangesAsync();

            var controller = new PredstavaController(baza);

            var rezultat = await controller.IsciPredstave(naslov);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            var odgovor = (OkObjectResult)rezultat;
            var predstave = (List<Predstava>)odgovor.Value!;

            Assert.AreEqual(stevilo, predstave.Count);

            if (!string.IsNullOrWhiteSpace(naslov))
            {
                Assert.IsTrue(predstave.All(p =>
                    p.Ime.Contains(naslov.Trim(),
                        StringComparison.OrdinalIgnoreCase)));
            }
        }

        [TestMethod]
        public async Task Test_IskanjePredstav_BrezRezultatov()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            baza.Predstave.Add(new Predstava { Ime = "Hamlet" });
            await baza.SaveChangesAsync();

            var controller = new PredstavaController(baza);

            var rezultat = await controller.IsciPredstave("Neobstojeca");

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            var odgovor = (OkObjectResult)rezultat;
            var sporocilo = odgovor.Value!.GetType()
                .GetProperty("Sporocilo")?
                .GetValue(odgovor.Value);

            Assert.AreEqual("Ni najdenih predstav.", sporocilo);
        }

        [TestMethod]
        public async Task Test_FiltriranjePredstavPoZanru()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                 .UseInMemoryDatabase(Guid.NewGuid().ToString())
                 .Options;

            using var baza = new BazaContext(options);

            var controller = new PredstavaController(baza);

            var zahteva = new PredstavaZahteva
            {
                Ime = "Odiseja",
                Opis = "V predstavi se dogaja to pa to, pa neki neki",
                Zanr = "Zgodovinski",
                Reziser = "Jakob Malik",
                Dolzina = 154,
                Zacetek = new DateTime(2015, 12, 31, 5, 10, 20)   // year, month, day, hour, min, seconds
            };

            await controller.DodajPredstavo(zahteva);

            var rezultat = await controller.IsciPoZanru("Zgodovinski");
            var odgovor = (OkObjectResult)rezultat;
            var predstave = (List<Predstava>)odgovor.Value!;

            Assert.AreEqual(1, predstave.Count);
        }

        [TestMethod]
        public async Task Test_FiltriranjePredstavPoZanru_BrezVnosa()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                 .UseInMemoryDatabase(Guid.NewGuid().ToString())
                 .Options;

            using var baza = new BazaContext(options);

            var controller = new PredstavaController(baza);

            var zahteva = new PredstavaZahteva
            {
                Ime = "Odiseja",
                Opis = "V predstavi se dogaja to pa to, pa neki neki",
                Zanr = "Zgodovinski",
                Reziser = "Jakob Malik",
                Dolzina = 154,
                Zacetek = new DateTime(2015, 12, 31, 5, 10, 20)   // year, month, day, hour, min, seconds
            };

            await controller.DodajPredstavo(zahteva);
            await controller.DodajPredstavo(zahteva);
            await controller.DodajPredstavo(zahteva);

            var rezultat = await controller.IsciPoZanru(null);
            var odgovor = (OkObjectResult)rezultat;
            var predstave = (List<Predstava>)odgovor.Value!;

            Assert.AreEqual(baza.Predstave.Count(), predstave.Count);
        }
    }
}