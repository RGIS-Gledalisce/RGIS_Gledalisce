using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class VlogeTests
    {
        [TestMethod]
        public void Test_Uporabnik_PrivzetaVloga()
        {
            var uporabnik = new Uporabnik();

            Assert.AreEqual("Uporabnik", uporabnik.Vloga);
        }

        [TestMethod]
        public async Task Test_Registracija_PrivzetaVloga()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var controller = new RegistracijaController(baza);

            var zahteva = new RegistracijaZahteva
            {
                Ime = "Test",
                Priimek = "Uporabnik",
                Email = "test@example.com",
                Geslo = "Test123!"
            };

            var rezultat = await controller.Registriraj(zahteva);

            var odgovor = Assert.IsInstanceOfType<ObjectResult>(rezultat);

            Assert.AreEqual(201, odgovor.StatusCode);

            var uporabnik = await baza.Uporabniki.SingleAsync();

            Assert.AreEqual("Uporabnik", uporabnik.Vloga);
        }

        [TestMethod]
        [DataRow("Uporabnik")]
        [DataRow("Administrator")]
        public async Task Test_Profil_Vloga(string vloga)
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var uporabnik = new Uporabnik { Vloga = vloga };
            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, uporabnik.Id.ToString())
            };

            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(
                            new ClaimsIdentity(claims, "TestAuth"))
                    }
                }
            };

            var rezultat = await controller.Profil();

            var odgovor = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            var podatki = odgovor.Value!;

            Assert.AreEqual(
                vloga,
                podatki.GetType().GetProperty("vloga")?.GetValue(podatki)
            );
        }
    }
}
