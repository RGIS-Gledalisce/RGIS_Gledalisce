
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
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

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
        public async Task Test_Profil_PodatkiUporabnika()
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var uporabnik = new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com",
                Vloga = "Uporabnik"
            };
            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            // Prijavni piškotek lahko vsebuje zastarele podatke.
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, uporabnik.Id.ToString()),
                new Claim(ClaimTypes.Name, "Staro ime"),
                new Claim(ClaimTypes.Email, "stari@example.com"),
                new Claim(ClaimTypes.Role, "Administrator")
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
            var rezultat = await controller.Profil();

            // Preverimo, ali metoda vrne 200 OK.
            var odgovor = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            // Preverimo podatke v odgovoru.
            PreveriProfil(JsonSerializer.SerializeToElement(odgovor.Value), uporabnik);
        }

        [TestMethod]
        public async Task Test_Profil_Http_VsakUporabnikVidiSamoSvojProfil()
        {
            string potBaze = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
            try
            {
                using var factory = new WebApplicationFactory<Program>()
                    .WithWebHostBuilder(builder =>
                    {
                        builder.UseEnvironment("Production");
                        builder.ConfigureAppConfiguration((_, config) =>
                            config.AddInMemoryCollection(new Dictionary<string, string?>
                            {
                                ["ConnectionStrings:DefaultConnection"] =
                                    $"Data Source={potBaze};Pooling=False"
                            }));
                    });

                var janez = new Uporabnik
                {
                    Ime = "Janez", Priimek = "Novak", Email = "janez@example.com"
                };
                var maja = new Uporabnik
                {
                    Ime = "Maja", Priimek = "Kranjc", Email = "maja@example.com"
                };
                const string geslo = "Test123!";
                var hasher = new PasswordHasher<Uporabnik>();
                janez.GesloHash = hasher.HashPassword(janez, geslo);
                maja.GesloHash = hasher.HashPassword(maja, geslo);

                using (var scope = factory.Services.CreateScope())
                {
                    var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
                    await baza.Database.EnsureCreatedAsync();
                    baza.Uporabniki.AddRange(janez, maja);
                    await baza.SaveChangesAsync();
                }

                var options = new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    BaseAddress = new Uri("https://localhost")
                };
                using var janezClient = factory.CreateClient(options);
                using var majaClient = factory.CreateClient(options);

                const string potProfila = "/api/prijava/profil";
                using var brezPrijave = await janezClient.GetAsync(potProfila);
                Assert.AreEqual(HttpStatusCode.Unauthorized, brezPrijave.StatusCode);

                using var prijavaJaneza = await janezClient.PostAsJsonAsync(
                    "/api/prijava", new { janez.Email, Geslo = geslo });
                using var prijavaMaje = await majaClient.PostAsJsonAsync(
                    "/api/prijava", new { maja.Email, Geslo = geslo });
                Assert.AreEqual(HttpStatusCode.OK, prijavaJaneza.StatusCode);
                Assert.AreEqual(HttpStatusCode.OK, prijavaMaje.StatusCode);

                using var tujiProfil = await janezClient.GetAsync($"{potProfila}?id={maja.Id}");
                Assert.AreEqual(HttpStatusCode.Forbidden, tujiProfil.StatusCode);

                using var profilJaneza = await janezClient.GetAsync(potProfila);
                using var profilMaje = await majaClient.GetAsync($"{potProfila}?id={maja.Id}");
                Assert.AreEqual(HttpStatusCode.OK, profilJaneza.StatusCode);
                Assert.AreEqual(HttpStatusCode.OK, profilMaje.StatusCode);
                PreveriProfil(await profilJaneza.Content.ReadFromJsonAsync<JsonElement>(), janez);
                PreveriProfil(await profilMaje.Content.ReadFromJsonAsync<JsonElement>(), maja);
            }
            finally
            {
                File.Delete(potBaze);
            }
        }

        private static void PreveriProfil(JsonElement profil, Uporabnik uporabnik)
        {
            Assert.IsFalse(profil.TryGetProperty("gesloHash", out _));
            Assert.AreEqual(uporabnik.Id.ToString(), profil.GetProperty("id").GetString());
            Assert.AreEqual(uporabnik.Ime, profil.GetProperty("ime").GetString());
            Assert.AreEqual(uporabnik.Priimek, profil.GetProperty("priimek").GetString());
            Assert.AreEqual(uporabnik.Email, profil.GetProperty("email").GetString());
            Assert.AreEqual(uporabnik.Vloga, profil.GetProperty("vloga").GetString());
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
        [DataRow(null, StatusCodes.Status401Unauthorized)]
        [DataRow("neveljaven", StatusCodes.Status401Unauthorized)]
        [DataRow("0", StatusCodes.Status401Unauthorized)]
        [DataRow("1", StatusCodes.Status404NotFound)]
        public async Task Test_Profil_ManjkajociPodatki(string? id, int status)
        {
            // Ustvarimo začasno podatkovno bazo.
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var identity = new ClaimsIdentity(authenticationType: "TestAuth");
            if (id != null)
            {
                identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, id));
            }

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            };

            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = httpContext
                }
            };

            // Pridobimo profil.
            var rezultat = await controller.Profil();
            var odgovor = Assert.IsInstanceOfType<StatusCodeResult>(rezultat);
            Assert.AreEqual(status, odgovor.StatusCode);
        }

    }
}
