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
    }
}
