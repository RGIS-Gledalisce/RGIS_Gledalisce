using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class PonastavitevGeslaTests
    {
        private class TestnaUra : TimeProvider
        {
            public DateTimeOffset Zdaj { get; set; } = DateTimeOffset.UtcNow;
            public override DateTimeOffset GetUtcNow() => Zdaj;
        }

        [TestMethod]
        public void Test_Predal_PotekKodeInPonovnaZahteva()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var ura = new TestnaUra();
            var predal = new TestniPredal(cache, ura);
            var ana = new Uporabnik { Id = 1, Email = "ana@example.com", GesloHash = "prvo" };
            predal.Poslji(ana);
            var koda = predal.Preberi(ana.Email)!;
            predal.Poslji(ana);
            Assert.AreEqual(koda, predal.Preberi(ana.Email));
            ura.Zdaj = ura.Zdaj.AddMinutes(10);
            Assert.IsFalse(predal.Porabi(ana, koda));
            predal.Poslji(ana);
            Assert.IsTrue(predal.Porabi(ana, predal.Preberi(ana.Email)!));
            Assert.IsNull(predal.Preberi(ana.Email));
            Assert.IsFalse(predal.Porabi(ana, koda));
        }

        [TestMethod]
        public void Test_Predal_DrugRacunAliSpremenjenoGeslo()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var predal = new TestniPredal(cache, TimeProvider.System);
            var ana = new Uporabnik { Id = 1, Email = "ana@example.com", GesloHash = "prvo" };
            predal.Poslji(ana);
            var koda = predal.Preberi(ana.Email)!;
            Assert.IsFalse(predal.Porabi(new Uporabnik { Id = 2, Email = ana.Email }, koda));
            ana.GesloHash = "drugo";
            Assert.IsFalse(predal.Porabi(ana, koda));
        }

        [TestMethod]
        public void Test_Predal_PetNapacnihPoskusov()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var predal = new TestniPredal(cache, TimeProvider.System);
            var ana = new Uporabnik { Id = 1, Email = "ana@example.com" };
            predal.Poslji(ana);
            var koda = predal.Preberi(ana.Email)!;
            for (int i = 0; i < 5; i++)
            {
                Assert.IsFalse(predal.Porabi(ana, "000000"));
            }
            Assert.IsFalse(predal.Porabi(ana, koda));
        }

        [TestMethod]
        [DataRow("Production", "test")]
        [DataRow("Development", "")]
        public async Task Test_Predal_NiDostopenBrezNastavitev(string okolje, string kljuc)
        {
            using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(okolje);
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["TestniPredalKljuc"] = kljuc }));
            });
            using var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
            client.DefaultRequestHeaders.Add("X-Testni-Kljuc", "test");
            var odgovor = await client.GetAsync("/api/testni-predal?email=ana@example.com");
            Assert.AreEqual(HttpStatusCode.NotFound, odgovor.StatusCode);
            var zahteva = await client.PostAsJsonAsync("/api/registracija/pozabljeno-geslo",
                new { email = "ana@example.com" });
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, zahteva.StatusCode);
        }

        [TestMethod]
        public async Task Test_PonastavitevGesla_BrezPrijave()
        {
            const string email = "ana@example.com";
            const string zahteva = "/api/registracija/pozabljeno-geslo";
            const string ponastavi = "/api/registracija/ponastavi-geslo";
            const string predal = "/api/testni-predal?email=" + email;
            string povezava = $"Data Source={Guid.NewGuid()};Mode=Memory;Cache=Shared;Pooling=False";
            await using var db = new SqliteConnection(povezava);
            await db.OpenAsync();
            using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = povezava,
                        ["TestniPredalKljuc"] = "test"
                    }));
            });
            using var scope = app.Services.CreateScope();
            var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
            await baza.Database.EnsureCreatedAsync();
            var options = new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") };
            using var staraSeja = app.CreateClient(options);
            using var client = app.CreateClient(options);
            var prijava = new { email, geslo = "StaroGeslo123!" };
            var registracija = new { ime = "Ana", priimek = "Kos", email, prijava.geslo };
            (await staraSeja.PostAsJsonAsync("/api/registracija", registracija)).EnsureSuccessStatusCode();
            (await staraSeja.PostAsJsonAsync("/api/prijava", prijava)).EnsureSuccessStatusCode();

            var neznan = await client.PostAsJsonAsync(zahteva, new { email = "drug@example.com" });
            var odgovor = await client.PostAsJsonAsync(zahteva, new { email = "ANA@example.com" });
            Assert.AreEqual(HttpStatusCode.OK, odgovor.StatusCode);
            Assert.AreEqual(await neznan.Content.ReadAsStringAsync(), await odgovor.Content.ReadAsStringAsync());
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.GetAsync(predal)).StatusCode);
            client.DefaultRequestHeaders.Add("X-Testni-Kljuc", "test");
            var posta = await client.GetFromJsonAsync<JsonElement>(predal);
            var koda = posta.GetProperty("koda").GetString();
            Assert.IsNotNull(koda);
            Assert.AreEqual(6, koda.Length);
            var novo = new { email, koda, novoGeslo = "NovoGeslo123!" };
            var napaka = await client.PostAsJsonAsync(ponastavi, new { email = "drug@example.com", koda, novo.novoGeslo });
            Assert.AreEqual(HttpStatusCode.BadRequest, napaka.StatusCode);
            var kratko = await client.PostAsJsonAsync(ponastavi, new { email, koda, novoGeslo = "123" });
            Assert.AreEqual(HttpStatusCode.BadRequest, kratko.StatusCode);
            var napacna = await client.PostAsJsonAsync(ponastavi, new { email, koda = "000000", novo.novoGeslo });
            Assert.AreEqual(HttpStatusCode.BadRequest, napacna.StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await client.PostAsJsonAsync(ponastavi, novo)).StatusCode);
            Assert.AreEqual(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(ponastavi, novo)).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await staraSeja.GetAsync("/api/prijava/profil")).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/prijava", prijava)).StatusCode);
            var novaPrijava = await client.PostAsJsonAsync("/api/prijava", new { email, geslo = novo.novoGeslo });
            Assert.AreEqual(HttpStatusCode.OK, novaPrijava.StatusCode);
        }
    }
}
