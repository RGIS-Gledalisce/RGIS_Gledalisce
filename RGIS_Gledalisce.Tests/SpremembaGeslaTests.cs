using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class SpremembaGeslaTests
    {
        private const string StaroGeslo = "StaroGeslo123!";
        private const string NovoGeslo = "Novo123!";

        [TestMethod]
        [DataRow(null, true, StaroGeslo, NovoGeslo, 401)]
        [DataRow("0", true, StaroGeslo, NovoGeslo, 401)]
        [DataRow("99", true, StaroGeslo, NovoGeslo, 401)]
        [DataRow("1", false, StaroGeslo, NovoGeslo, 401)]
        [DataRow("1", true, "NapacnoGeslo", NovoGeslo, 400)]
        [DataRow("1", true, StaroGeslo, StaroGeslo, 400)]
        public async Task Test_SpremeniGeslo_ZavrnjenaSprememba(
            string? id, bool aktiven, string staro, string novo, int status)
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            using var baza = new BazaContext(options);
            var uporabnik = new Uporabnik { Id = 1, Email = "ana@example.com", Aktiven = aktiven };
            var hasher = new PasswordHasher<Uporabnik>();
            string prvotniHash = hasher.HashPassword(uporabnik, StaroGeslo);
            uporabnik.GesloHash = prvotniHash;
            baza.Uporabniki.Add(uporabnik);
            await baza.SaveChangesAsync();

            var http = new DefaultHttpContext();
            if (id != null)
            {
                var identiteta = new ClaimsIdentity("Test");
                identiteta.AddClaim(new Claim(ClaimTypes.NameIdentifier, id));
                http.User = new ClaimsPrincipal(identiteta);
            }
            var controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext { HttpContext = http }
            };
            var zahteva = new SpremeniGesloZahteva { StaroGeslo = staro, NovoGeslo = novo };
            var rezultat = await controller.SpremeniGeslo(zahteva);

            if (status == 401)
                Assert.IsInstanceOfType<UnauthorizedResult>(rezultat);
            else
                Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
            Assert.AreEqual(prvotniHash, (await baza.Uporabniki.AsNoTracking().SingleAsync()).GesloHash);
        }

        [TestMethod]
        public async Task Test_SpremeniGeslo_PrijavaInSeje()
        {
            string povezava = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared;Pooling=False";
            await using var db = new SqliteConnection(povezava);
            await db.OpenAsync();
            using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = povezava }));
            });
            using var scope = app.Services.CreateScope();
            var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
            await baza.Database.EnsureCreatedAsync();
            var options = new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") };
            using var prva = app.CreateClient(options);
            using var druga = app.CreateClient(options);
            const string pot = "/api/prijava/spremeni-geslo";
            const string profil = "/api/prijava/profil";
            const string email = "ana@example.com";
            var prijava = new { email, geslo = StaroGeslo };
            var registracija = new { ime = "Ana", priimek = "Kos", email, geslo = StaroGeslo };
            var zahteva = new { staroGeslo = StaroGeslo, novoGeslo = NovoGeslo };
            (await prva.PostAsJsonAsync("/api/registracija", registracija)).EnsureSuccessStatusCode();
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await prva.PutAsJsonAsync(pot, zahteva)).StatusCode);

            // Isti uporabnik je prijavljen v dveh brskalnikih.
            (await prva.PostAsJsonAsync("/api/prijava", prijava)).EnsureSuccessStatusCode();
            (await druga.PostAsJsonAsync("/api/prijava", prijava)).EnsureSuccessStatusCode();
            var kratko = new { staroGeslo = StaroGeslo, novoGeslo = "1234567" };
            Assert.AreEqual(HttpStatusCode.BadRequest, (await prva.PutAsJsonAsync(pot, kratko)).StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await druga.GetAsync(profil)).StatusCode);

            Assert.AreEqual(HttpStatusCode.OK, (await prva.PutAsJsonAsync(pot, zahteva)).StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await prva.GetAsync(profil)).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await druga.GetAsync(profil)).StatusCode);

            var uporabnik = await baza.Uporabniki.AsNoTracking().SingleAsync();
            Assert.AreNotEqual(NovoGeslo, uporabnik.GesloHash);
            var staraPrijava = await druga.PostAsJsonAsync("/api/prijava", prijava);
            Assert.AreEqual(HttpStatusCode.Unauthorized, staraPrijava.StatusCode);
            var novaPrijava = await druga.PostAsJsonAsync("/api/prijava", new { email, geslo = NovoGeslo });
            Assert.AreEqual(HttpStatusCode.OK, novaPrijava.StatusCode);
        }
    }
}
