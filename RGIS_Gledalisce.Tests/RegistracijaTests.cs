
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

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
        [DataRow(nameof(RegistracijaZahteva.Ime), null)]
        [DataRow(nameof(RegistracijaZahteva.Ime), "")]
        [DataRow(nameof(RegistracijaZahteva.Ime), "   ")]
        [DataRow(nameof(RegistracijaZahteva.Priimek), null)]
        [DataRow(nameof(RegistracijaZahteva.Priimek), "")]
        [DataRow(nameof(RegistracijaZahteva.Priimek), "   ")]
        [DataRow(nameof(RegistracijaZahteva.Email), null)]
        [DataRow(nameof(RegistracijaZahteva.Email), "")]
        [DataRow(nameof(RegistracijaZahteva.Email), "   ")]
        [DataRow(nameof(RegistracijaZahteva.Geslo), null)]
        [DataRow(nameof(RegistracijaZahteva.Geslo), "")]
        [DataRow(nameof(RegistracijaZahteva.Geslo), "   ")]
        public async Task Test_Registracija_ManjkaObveznoPolje(string polje, string? vrednost)
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);
            var controller = new RegistracijaController(baza);
            var zahteva = VeljavnaZahteva();
            typeof(RegistracijaZahteva).GetProperty(polje)!.SetValue(zahteva, vrednost);

            var rezultat = await controller.Registriraj(zahteva);

            var odgovor = Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
            Assert.AreEqual("Vsa polja so obvezna.", odgovor.Value);
            Assert.IsFalse(await baza.Uporabniki.AnyAsync());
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
        [DataRow("janez@gmail.com")]
        [DataRow("  Janez@Gmail.com  ")]
        public async Task Test_Registracija_ObstojecUporabnik(string email)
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
                Email = email,
                Geslo = "Geslo123!"
            };

            var rezultat = await controller.Registriraj(zahteva);

            // Preverimo, ali dobimo odgovor 409 Conflict.
            var odgovor = Assert.IsInstanceOfType<ConflictObjectResult>(rezultat);
            Assert.AreEqual("Uporabnik s tem e-postnim naslovom ze obstaja.", odgovor.Value);
            Assert.AreEqual(1, await baza.Uporabniki.CountAsync());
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
                Email = "  Janez@Gmail.com  ",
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

        [TestMethod]
        public async Task Test_Registracija_SocasnaRegistracija()
        {
            string povezava = PovezavaZaTestnoBazo();
            await using var testnaBaza = new SqliteConnection(povezava);
            await testnaBaza.OpenAsync();

            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseSqlite(povezava)
                .AddInterceptors(new SocasnoShranjevanje())
                .Options;

            await using var prvaBaza = new BazaContext(options);
            await using var drugaBaza = new BazaContext(options);
            await prvaBaza.Database.EnsureCreatedAsync();

            var prviController = new RegistracijaController(prvaBaza);
            var drugiController = new RegistracijaController(drugaBaza);

            var rezultati = await Task.WhenAll(
                prviController.Registriraj(VeljavnaZahteva()),
                drugiController.Registriraj(VeljavnaZahteva()));

            Assert.AreEqual(1, rezultati.OfType<ObjectResult>().Count(r => r.StatusCode == 201));
            var konflikt = rezultati.OfType<ConflictObjectResult>().Single();
            Assert.AreEqual("Uporabnik s tem e-postnim naslovom ze obstaja.", konflikt.Value);

            await using var preverjanje = new BazaContext(options);
            var uporabnik = await preverjanje.Uporabniki.SingleAsync();
            Assert.AreEqual("janez@gmail.com", uporabnik.Email);
        }


        [TestMethod]
        [DataRow(null)]
        [DataRow("Administrator")]
        public async Task Test_Registracija_Http(string? vloga)
        {
            string povezava = PovezavaZaTestnoBazo();
            await using var testnaBaza = new SqliteConnection(povezava);
            await testnaBaza.OpenAsync();

            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");
                    builder.ConfigureAppConfiguration((_, config) =>
                    {
                        config.AddInMemoryCollection(new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:DefaultConnection"] = povezava
                        });
                    });
                });

            using (var scope = factory.Services.CreateScope())
            {
                var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
                await baza.Database.EnsureCreatedAsync();
            }

            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });

            var zahteva = VeljavnaZahteva();
            var podatki = new Dictionary<string, string>
            {
                ["ime"] = zahteva.Ime,
                ["priimek"] = zahteva.Priimek,
                ["email"] = zahteva.Email,
                ["geslo"] = zahteva.Geslo
            };
            if (vloga != null)
            {
                podatki["vloga"] = vloga;
            }

            using var response = await client.PostAsJsonAsync("/api/registracija", podatki);
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);

            using var scopePreverjanje = factory.Services.CreateScope();
            var bazaPreverjanje = scopePreverjanje.ServiceProvider.GetRequiredService<BazaContext>();
            var uporabnik = await bazaPreverjanje.Uporabniki.SingleAsync();
            Assert.AreEqual("Uporabnik", uporabnik.Vloga);
            Assert.AreEqual("janez@gmail.com", uporabnik.Email);

            string vsebina = await response.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(vsebina);
            var odgovor = json.RootElement;
            Assert.AreEqual(uporabnik.Id, odgovor.GetProperty("id").GetInt32());
            Assert.AreEqual(uporabnik.Email, odgovor.GetProperty("email").GetString());
            Assert.IsFalse(odgovor.TryGetProperty("geslo", out _));
            Assert.IsFalse(odgovor.TryGetProperty("gesloHash", out _));
            Assert.IsFalse(vsebina.Contains(zahteva.Geslo, StringComparison.Ordinal));
            Assert.IsFalse(vsebina.Contains(uporabnik.GesloHash, StringComparison.Ordinal));
        }


        private static RegistracijaZahteva VeljavnaZahteva()
        {
            return new RegistracijaZahteva
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com",
                Geslo = "Geslo123!"
            };
        }

        private static string PovezavaZaTestnoBazo()
        {
            return $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False";
        }

        private sealed class SocasnoShranjevanje : SaveChangesInterceptor
        {
            private readonly TaskCompletionSource _obaPoskusa = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _steviloPoskusov;

            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
                DbContextEventData eventData, InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                // Počakamo, da oba poskusa zaključita preverjanje obstoječega uporabnika.
                if (Interlocked.Increment(ref _steviloPoskusov) == 2)
                {
                    _obaPoskusa.SetResult();
                }

                await _obaPoskusa.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
                return result;
            }
        }

        [TestMethod]
        public async Task Test_SpremeniGeslo_GesloJeSpremenjeno()
        {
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

            var hasher = new PasswordHasher<Uporabnik>();

            uporabnik.GesloHash = hasher.HashPassword(
                uporabnik, "StaroGeslo123!");

            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var controller = TestUtils.UstvariAvtenticiranController(baza, uporabnik.Id);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, uporabnik.Id.ToString())
            };

            var identity = new ClaimsIdentity(
                claims, CookieAuthenticationDefaults.AuthenticationScheme);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };

            var zahteva = new PonastaviGesloZahteva
            {
                StaroGeslo = "StaroGeslo123!",
                NovoGeslo = "NovoGeslo123!"
            };

            var rezultat = await controller.PonastavitevGesla(zahteva);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            var posodobljenUporabnik = await baza.Uporabniki
                .SingleAsync();

            Assert.AreNotEqual("StaroGeslo123!", posodobljenUporabnik.GesloHash);

            var preverjanje = hasher.VerifyHashedPassword(
                posodobljenUporabnik,
                posodobljenUporabnik.GesloHash,
                "NovoGeslo123!");

            Assert.AreNotEqual(
                PasswordVerificationResult.Failed,
                preverjanje);

            Assert.AreEqual(
                PasswordVerificationResult.Failed,
                hasher.VerifyHashedPassword(
                    posodobljenUporabnik,
                    posodobljenUporabnik.GesloHash,
                    "StaroGeslo123!"));
        }

        [TestMethod]
        public async Task Test_SpremeniGeslo_NapacnoStaroGeslo()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var uporabnik = new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com"
            };

            var hasher = new PasswordHasher<Uporabnik>();

            uporabnik.GesloHash = hasher.HashPassword(
                uporabnik, "StaroGeslo123!");

            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var originalHash = uporabnik.GesloHash;

            var controller = TestUtils.UstvariAvtenticiranController(baza, uporabnik.Id);

            var zahteva = new PonastaviGesloZahteva
            {
                StaroGeslo = "NapacnoGeslo123!",
                NovoGeslo = "NovoGeslo123!"
            };

            var rezultat = await controller.PonastavitevGesla(zahteva);

            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);

            Assert.AreEqual(originalHash, uporabnik.GesloHash);
        }

        [TestMethod]
        [DataRow(null, "NovoGeslo123!")]
        [DataRow("", "NovoGeslo123!")]
        [DataRow("   ", "NovoGeslo123!")]
        [DataRow("StaroGeslo123!", null)]
        [DataRow("StaroGeslo123!", "")]
        [DataRow("StaroGeslo123!", "   ")]
        public async Task Test_SpremeniGeslo_PraznaPolja(
        string? staroGeslo, string? novoGeslo)
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var uporabnik = new Uporabnik
            {
                Ime = "Janez",
                Priimek = "Novak",
                Email = "janez@gmail.com",
                GesloHash = "test"
            };

            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var controller = TestUtils.UstvariAvtenticiranController(baza, uporabnik.Id);

            var zahteva = new PonastaviGesloZahteva
            {
                StaroGeslo = staroGeslo!,
                NovoGeslo = novoGeslo!
            };

            var rezultat = await controller.PonastavitevGesla(zahteva);

            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);

            Assert.AreEqual("test", uporabnik.GesloHash);
        }

        [TestMethod]
        public async Task Test_SpremeniGeslo_NeprijavljenUporabnik()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            using var baza = new BazaContext(options);

            var controller = TestUtils.UstvariNeavtenticiranController(baza);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };

            var zahteva = new PonastaviGesloZahteva
            {
                StaroGeslo = "StaroGeslo123!",
                NovoGeslo = "NovoGeslo123!"
            };

            var rezultat = await controller.PonastavitevGesla(zahteva);

            Assert.IsInstanceOfType<UnauthorizedResult>(rezultat);
        }
    }
}
