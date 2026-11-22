
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class RegistracijaTests
    {
        [TestMethod]
        public async Task Test_Registracija_PraznaPolja()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Ustvarimo kontroler, ki ga želimo testirati.
            var controller = new RegistracijaController(baza);

            // Pripravimo zahtevo s praznimi podatki.
            var zahteva = new RegistracijaZahteva
            {
                Ime = "",
                Priimek = "",
                Email = "",
                Geslo = ""
            };

            // Pokličemo metodo za registracijo.
            var rezultat = await controller.Registriraj(zahteva);

            // Preverimo, ali je registracija zavrnjena.
            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Registracija_NapacenEmail()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var controller = new RegistracijaController(baza);

            // Pripravimo zahtevo z neveljavnim e-poštnim naslovom.
            var zahteva = new RegistracijaZahteva
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "napacen-email",
                Geslo = "Geslo123!"
            };

            // Pokličemo metodo za registracijo.
            var rezultat = await controller.Registriraj(zahteva);

            // Preverimo, ali je registracija zavrnjena.
            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Registracija_ObstojecUporabnik()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // V bazo dodamo uporabnika, ki že obstaja.
            baza.Uporabniki.Add(new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com",
                GesloHash = "test"
            });

            await baza.SaveChangesAsync();

            var controller = new RegistracijaController(baza);

            // Poskusimo registrirati uporabnika z istim e-poštnim naslovom.
            var zahteva = new RegistracijaZahteva
            {
                Ime = "Marko",
                Priimek = "Novak",
                Email = "janez@gmail.com",
                Geslo = "Geslo123!"
            };

            var rezultat = await controller.Registriraj(zahteva);

            // Preverimo, ali dobimo odgovor 409 Conflict.
            Assert.IsInstanceOfType<ConflictObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Registracija_Uspesna()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var controller = new RegistracijaController(baza);

            // Pripravimo veljavne podatke za registracijo.
            var zahteva = new RegistracijaZahteva
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "Janez@Gmail.com",
                Geslo = "Geslo123!"
            };

            // Izvedemo registracijo.
            var rezultat = await controller.Registriraj(zahteva);

            // Preverimo HTTP status 201.
            var odgovor = Assert.IsInstanceOfType<ObjectResult>(rezultat);
            Assert.AreEqual(201, odgovor.StatusCode);

            // Preverimo, ali je uporabnik shranjen v bazo.
            var uporabnik = await baza.Uporabniki.SingleAsync();

            Assert.AreEqual("Janez", uporabnik.Ime);
            Assert.AreEqual("Novak", uporabnik.Priimek);
            Assert.AreEqual("janez@gmail.com", uporabnik.Email);

            // Preverimo, ali geslo ni shranjeno kot navadno besedilo.
            Assert.AreNotEqual(zahteva.Geslo, uporabnik.GesloHash);

            // Preverimo, ali se shranjeni hash ujema z geslom.
            var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Uporabnik>();

            var preverjanje = hasher.VerifyHashedPassword(
                uporabnik,
                uporabnik.GesloHash,
                zahteva.Geslo
            );

            Assert.AreNotEqual(
                Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed,
                preverjanje
            );
        }

    }
}
