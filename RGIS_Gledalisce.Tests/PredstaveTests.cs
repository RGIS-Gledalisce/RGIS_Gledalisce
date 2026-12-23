using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class PredstaveTests
    {
        [TestMethod]
         public async Task Test_VrniPredstave()
         {
            var options = new DbContextOptionsBuilder<BazaContext>()
               .UseInMemoryDatabase(Guid.NewGuid().ToString())
               .Options;

            using var baza = new BazaContext(options);

            var controller = new PredstavaController(baza);

            var rezultat = await controller.VrniPredstave();

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
         }

        [TestMethod]
        public async Task Test_DodajPredstavo_UspesnoDodajanje()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var controller = new PredstavaController(baza);
            int velikostBaze = baza.Predstave.Count();

            var zahteva = new PredstavaZahteva
            {
                Ime = "Odiseja",
                Opis = "V predstavi se dogaja to pa to, pa neki neki",
                Zanr = "Zgodovinski",
                Reziser = "Jakob Malik",
                Dolzina = 154,
                Zacetek = new DateTime(2015, 12, 31, 5, 10, 20)   // year, month, day, hour, min, seconds
            };

            var rezultat = await controller.DodajPredstavo(zahteva);

            Assert.AreEqual(velikostBaze + 1, baza.Predstave.Count());

        }
         

        [TestMethod]
         public async Task Test_OdstraniPredstavo_UspesnoBrisanje()  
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

            var dodaj = await controller.DodajPredstavo(zahteva);

            var okResult = dodaj as OkObjectResult;
            var predstava = okResult.Value as Predstava;

            var rezultat = await controller.OdstraniPredstavo(predstava.Id);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            Assert.AreEqual(0, baza.Predstave.Count());
         }

        [TestMethod]
        public async Task Test_OdstraniPredstavo_PredstavaNeObstaja()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);
            var controller = new PredstavaController(baza);

            var rezultat = await controller.OdstraniPredstavo(-1);

            Assert.IsInstanceOfType<NotFoundObjectResult>(rezultat);
        }


        [TestMethod]
         public async Task Test_UrediPredstavo_UspesnoUrejanje() 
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
            var dodaj = await controller.DodajPredstavo(zahteva);

            var okResult = dodaj as OkObjectResult;
            var predstava = okResult.Value as Predstava;

            var posodobljena = new PredstavaZahteva
            {
                Ime = "Bacek Jon",
                Opis = "V predstavi se dogaja to pa to, pa neki neki",
                Zanr = "Mladinski",
                Reziser = "Jakob Malik",
                Dolzina = 90,
                Zacetek = new DateTime(2015, 12, 31, 5, 10, 20)  
            };

            var rezultat = await controller.UrediPredstavo(predstava.Id, posodobljena);

            Assert.AreEqual("Bacek Jon", baza.Predstave.First().Ime);
            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
         }

        [TestMethod]
        public async Task Test_UrediPredstavo_PredstavaNeObstaja()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);
            var controller = new PredstavaController(baza);

            var zahteva = new PredstavaZahteva
            {
                Ime = "Bacek Jon",
                Opis = "Opis predstave",
                Zanr = "Mladinski",
                Reziser = "Jakob Malik",
                Dolzina = 90,
                Zacetek = new DateTime(2015, 12, 31)
            };

            var rezultat = await controller.UrediPredstavo(-1, zahteva);

            Assert.IsInstanceOfType<NotFoundObjectResult>(rezultat);
        }

        [TestMethod]
        public async Task Test_PredstaveTedna_PravilnoZaporedje()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
               .UseInMemoryDatabase(Guid.NewGuid().ToString())
               .Options;

            using var baza = new BazaContext(options);
            var predstavaController = new PredstavaController(baza);
            var terminController = new TerminController(baza);

            var zahteva1 = new PredstavaZahteva
            {
                Ime = "Bacek Jon",
                Opis = "Opis predstave",
                Zanr = "Mladinski",
                Reziser = "Jakob Malik",
                Dolzina = 90,
                Zacetek = new DateTime(2026, 12, 15)
            };
            var zahteva2 = new PredstavaZahteva
            {
                Ime = "Fantom iz opere",
                Opis = "Opis druge predstave",
                Zanr = "Drama",
                Reziser = "Marcel Mili",
                Dolzina = 160,
                Zacetek = new DateTime(2026, 12, 17)
            };

            await predstavaController.DodajPredstavo(zahteva1);
            await predstavaController.DodajPredstavo(zahteva2);

            var termini = new List<Termin>
            {
                new Termin
                {
                    PredstavaId = 1,
                    Zacetek = DateTime.Today,
                    Dvorana = "Velika dvorana",
                    Kapaciteta = 150,
                    ProdaneKarte = 80
                },
                new Termin
                {
                    PredstavaId = 1,
                    Zacetek = DateTime.Today,
                    Dvorana = "Mala dvorana",
                    Kapaciteta = 100,
                    ProdaneKarte = 50
                },
                new Termin
                {
                    PredstavaId = 2,
                    Zacetek = DateTime.Today,
                    Dvorana = "Velika dvorana",
                    Kapaciteta = 200,
                    ProdaneKarte = 120
                }
            };

            baza.Termini.AddRange(termini);
            await baza.SaveChangesAsync();

            var rezultat = await predstavaController.PredstaveTedna() as OkObjectResult;

            var seznam = rezultat.Value as List<PredstaveTednaZahteva>;     // "pridobi" seznam za pregled

            Assert.IsNotNull(seznam);

            Assert.AreEqual(2, seznam.Count);       // prever število predstav na seznamu

            Assert.AreEqual("Bacek Jon", seznam[0].Predstava.Ime);      // preveri predstavo na prvem mestu - tisto z največ ogledi
            Assert.AreEqual(130, seznam[0].Ogledi);

            Assert.AreEqual("Fantom iz opere", seznam[1].Predstava.Ime);        // preveri predstavo na drugem mesto 
            Assert.AreEqual(120, seznam[1].Ogledi);

            Assert.IsTrue(seznam[0].Ogledi > seznam[1].Ogledi);     // preveri če gre od največ ogledov proti najmanj
        }

        [TestMethod]
        public async Task Test_PodrobnostiPredstave_VrnePravo()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
               .UseInMemoryDatabase(Guid.NewGuid().ToString())
               .Options;

            using var baza = new BazaContext(options);
            var controller = new PredstavaController(baza);

            var zahteva = new PredstavaZahteva
            {
                Ime = "Fantom iz opere",
                Opis = "Opis druge predstave",
                Zanr = "Drama",
                Reziser = "Marcel Mili",
                Dolzina = 160,
                Zacetek = new DateTime(2026, 12, 17)
            };
            var novaPredstavaObj = await controller.DodajPredstavo(zahteva) as OkObjectResult;
            var novaPredstava = novaPredstavaObj.Value as Predstava;

            var pridobljenaPredstavaObj = await controller.PodrobnostiPredstave(novaPredstava.Id) as OkObjectResult;
            var pridobljenaPredstava = pridobljenaPredstavaObj.Value as Predstava;

            Assert.AreEqual(novaPredstava, pridobljenaPredstava);
        }

        [TestMethod]
        public async Task Test_PodrobnostiPredstave_VrneNapacno()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
               .UseInMemoryDatabase(Guid.NewGuid().ToString())
               .Options;

            using var baza = new BazaContext(options);
            var controller = new PredstavaController(baza);

            var zahteva = new PredstavaZahteva
            {
                Ime = "Fantom iz opere",
                Opis = "Opis druge predstave",
                Zanr = "Drama",
                Reziser = "Marcel Mili",
                Dolzina = 160,
                Zacetek = new DateTime(2026, 12, 17)
            };
            var novaPredstavaObj = await controller.DodajPredstavo(zahteva) as OkObjectResult;
            var novaPredstava = novaPredstavaObj.Value as Predstava;

            var pridobljenaPredstavaObj = await controller.PodrobnostiPredstave(20000);

            Assert.IsInstanceOfType<NotFoundObjectResult>(pridobljenaPredstavaObj);
        }
    }
}
