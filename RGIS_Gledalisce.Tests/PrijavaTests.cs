
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class PrijavaTests
    {
        [TestMethod]
        public async Task Test_Prijava_PraznaPolja()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Ustvarimo kontroler za prijavo.
            var controller = new PrijavaController(baza);

            // Pripravimo zahtevo s praznimi podatki.
            var zahteva = new PrijavaZahteva
            {
                Email = "",
                Geslo = ""
            };

            // Poskusimo prijaviti uporabnika.
            var rezultat = await controller.Prijava(zahteva);

            // Preverimo, ali API vrne 400 Bad Request.
            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Prijava_NeobstojecUporabnik()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Ustvarimo kontroler za prijavo.
            var controller = new PrijavaController(baza);

            // Poskusimo prijavo z neobstoječim uporabnikom.
            var zahteva = new PrijavaZahteva
            {
                Email = "neobstaja@gmail.com",
                Geslo = "Geslo123!"
            };

            // Pokličemo metodo za prijavo.
            var rezultat = await controller.Prijava(zahteva);

            // Preverimo, ali prijava vrne 401 Unauthorized.
            Assert.IsInstanceOfType<UnauthorizedObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Prijava_NapacnoGeslo()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Ustvarimo uporabnika s pravilnim geslom.
            var uporabnik = new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com"
            };

            // Geslo pretvorimo v hash, enako kot pri registraciji.
            var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<Uporabnik>();

            uporabnik.GesloHash = hasher.HashPassword(
                uporabnik,
                "PravilnoGeslo123!"
            );

            // Uporabnika shranimo v začasno bazo.
            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var controller = new PrijavaController(baza);

            // Poskusimo prijavo z napačnim geslom.
            var zahteva = new PrijavaZahteva
            {
                Email = "janez@gmail.com",
                Geslo = "NapacnoGeslo123!"
            };

            // Pokličemo metodo za prijavo.
            var rezultat = await controller.Prijava(zahteva);

            // Preverimo, ali prijava vrne 401 Unauthorized.
            Assert.IsInstanceOfType<UnauthorizedObjectResult>(rezultat);
        }


        [TestMethod]
        public async Task Test_Prijava_Uspesna()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Ustvarimo uporabnika s pravilnim geslom.
            var uporabnik = new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com"
            };

            var hasher = new PasswordHasher<Uporabnik>();

            uporabnik.GesloHash = hasher.HashPassword(
                uporabnik,
                "Geslo123!"
            );

            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            // Pripravimo testno avtentikacijo.
            var services = new ServiceCollection();

            services.AddLogging();
            services.AddAuthentication(
                CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie();

            using var provider = services.BuildServiceProvider();

            var httpContext = new DefaultHttpContext
            {
                RequestServices = provider
            };

            // Ustvarimo kontroler in mu nastavimo HttpContext.
            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                }
            };

            // Pripravimo pravilne prijavne podatke.
            var zahteva = new PrijavaZahteva
            {
                Email = "janez@gmail.com",
                Geslo = "Geslo123!"
            };

            // Izvedemo prijavo.
            var rezultat = await controller.Prijava(zahteva);

            // Preverimo, ali je prijava uspešna.
            Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            // Preverimo, ali je ustvarjen prijavni piškotek.
            Assert.IsTrue(
                httpContext.Response.Headers.ContainsKey("Set-Cookie")
            );
        }



        [TestMethod]
        public void Test_Profil_PodatkiUporabnika()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Pripravimo podatke prijavljenega uporabnika.
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Name, "Janez"),
                new Claim(ClaimTypes.Email, "janez@gmail.com")
            };

            var identity = new ClaimsIdentity(claims, "TestAuth");

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            };

            // Ustvarimo kontroler s testnim uporabnikom.
            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                }
            };

            // Pridobimo profil uporabnika.
            var rezultat = controller.Profil();

            // Preverimo, ali metoda vrne 200 OK.
            var odgovor = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            // Preverimo podatke v odgovoru.
            var podatki = odgovor.Value!;

            Assert.AreEqual(
                "1",
                podatki.GetType().GetProperty("id")?.GetValue(podatki)
            );

            Assert.AreEqual(
                "Janez",
                podatki.GetType().GetProperty("ime")?.GetValue(podatki)
            );

            Assert.AreEqual(
                "janez@gmail.com",
                podatki.GetType().GetProperty("email")?.GetValue(podatki)
            );
        }


        [TestMethod]
        public async Task Test_Odjava_Uspesna()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Pripravimo testno avtentikacijo.
            var services = new ServiceCollection();

            services.AddLogging();
            services.AddAuthentication(
                CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie();

            using var provider = services.BuildServiceProvider();

            var httpContext = new DefaultHttpContext
            {
                RequestServices = provider
            };

            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                }
            };

            // Izvedemo odjavo.
            var rezultat = await controller.Odjava();

            // Preverimo uspešen odgovor.
            Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            // Preverimo, ali je bil poslan piškotek za odjavo.
            Assert.IsTrue(
                httpContext.Response.Headers.ContainsKey("Set-Cookie")
            );
        }


        [TestMethod]
        public void Test_Profil_ManjkajociPodatki()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            // Uporabnik nima nastavljenih podatkov.
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(authenticationType: "TestAuth"))
            };

            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                }
            };

            // Pridobimo profil.
            var rezultat = controller.Profil();

            var odgovor = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            // Preverimo, da metoda vrne odgovor.
            Assert.IsNotNull(odgovor.Value);
        }

    }
}
