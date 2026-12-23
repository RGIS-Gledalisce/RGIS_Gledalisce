using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class SpremembaTerminaTests
{
    [TestMethod]
    [DataRow("PUT", "Sprememba", 200)]
    [DataRow("PUT", "IstiCas", 200)]
    [DataRow("PUT", "ZasedenaDvorana", 409)]
    [DataRow("PUT", "OdpovedanaDvorana", 200)]
    [DataRow("PUT", "BrezDatuma", 400)]
    [DataRow("PUT", "BrezUre", 400)]
    [DataRow("PUT", "Preteklost", 400)]
    [DataRow("PUT", "NeobstojeciTermin", 404)]
    [DataRow("PUT", "Odpovedan", 409)]
    [DataRow("PUT", "Uporabnik", 403)]
    [DataRow("PUT", "Gost", 401)]
    [DataRow("DELETE", "Odpoved", 200)]
    [DataRow("DELETE", "NeobstojeciTermin", 404)]
    [DataRow("DELETE", "Odpovedan", 409)]
    [DataRow("DELETE", "Uporabnik", 403)]
    [DataRow("DELETE", "Gost", 401)]
    public async Task Test_SpremembaAliOdpoved(
        string metoda, string primer, int status)
    {
        string potBaze = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid() + ".db");

        try
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Production");

                    builder.ConfigureAppConfiguration((context, config) =>
                    {
                        config.AddInMemoryCollection(
                            new Dictionary<string, string?>
                            {
                                ["ConnectionStrings:DefaultConnection"] =
                                    $"Data Source={potBaze};Pooling=False"
                            });
                    });
                });

            using var scope = factory.Services.CreateScope();

            var baza = scope.ServiceProvider
                .GetRequiredService<BazaContext>();

            await baza.Database.EnsureCreatedAsync();

            var uporabnik = new Uporabnik
            {
                Ime = "Test",
                Priimek = "Uporabnik",
                Email = "test@example.com",
                Vloga = "Uporabnik"
            };

            var administrator = new Uporabnik
            {
                Ime = "Test",
                Priimek = "Administrator",
                Email = "admin@example.com",
                Vloga = "Administrator"
            };

            var hasher = new PasswordHasher<Uporabnik>();

            uporabnik.GesloHash =
                hasher.HashPassword(uporabnik, "Test123!");

            administrator.GesloHash =
                hasher.HashPassword(administrator, "Admin123!");

            var predstava = new Predstava
            {
                Ime = "Hamlet",
                Opis = "Testna predstava",
                Zanr = "Drama",
                Reziser = "Test",
                Dolzina = 120,
                Zacetek = DateTime.Now.AddDays(10)
            };

            baza.Uporabniki.AddRange(uporabnik, administrator);
            baza.Predstave.Add(predstava);

            await baza.SaveChangesAsync();

            DateTime stariDatum = DateTime.Today.AddDays(15).AddHours(19);
            DateTime noviDatum = DateTime.Today.AddDays(16).AddHours(20);

            var termin = new Termin
            {
                PredstavaId = predstava.Id,
                Zacetek = stariDatum,
                Dvorana = "Velika dvorana",
                Odpovedan = primer == "Odpovedan"
            };

            baza.Termini.Add(termin);

            if (primer == "ZasedenaDvorana" ||
                primer == "OdpovedanaDvorana")
            {
                baza.Termini.Add(new Termin
                {
                    PredstavaId = predstava.Id,
                    Zacetek = noviDatum,
                    Dvorana = "Velika dvorana",
                    Odpovedan = primer == "OdpovedanaDvorana"
                });
            }

            await baza.SaveChangesAsync();

            if (!termin.Odpovedan)
            {
                baza.ZacasneRezervacije.Add(new ZacasnaRezervacija
                {
                    TerminId = termin.Id,
                    UporabnikId = uporabnik.Id,
                    Vrsta = 1,
                    Sedez = 1,
                    PotekaOb = DateTime.Now.AddMinutes(10)
                });

                await baza.SaveChangesAsync();
            }

            using var client = factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    BaseAddress = new Uri("https://localhost")
                });

            if (primer != "Gost")
            {
                var prijava = await client.PostAsJsonAsync(
                    "/api/prijava",
                    new
                    {
                        Email = primer == "Uporabnik"
                            ? "test@example.com"
                            : "admin@example.com",
                        Geslo = primer == "Uporabnik"
                            ? "Test123!"
                            : "Admin123!"
                    });

                Assert.AreEqual(HttpStatusCode.OK, prijava.StatusCode);
            }

            int id = primer == "NeobstojeciTermin"
                ? 99999
                : termin.Id;

            DateTime datum = primer switch
            {
                "Preteklost" => DateTime.Today.AddDays(-1),
                "IstiCas" => stariDatum,
                _ => noviDatum
            };

            string? zacetek = primer switch
            {
                "BrezDatuma" => null,
                "BrezUre" => datum.ToString("yyyy-MM-dd"),
                _ => datum.ToString("yyyy-MM-ddTHH:mm:ss")
            };

            using var rezultat = metoda == "PUT"
                ? await client.PutAsJsonAsync(
                    $"/api/termin/{id}", new { Zacetek = zacetek })
                : await client.DeleteAsync($"/api/termin/{id}");

            Assert.AreEqual(status, (int)rezultat.StatusCode);

            baza.ChangeTracker.Clear();

            var shranjenTermin = await baza.Termini.SingleAsync(
                t => t.Id == termin.Id);

            if (status != 200)
            {
                Assert.AreEqual(stariDatum, shranjenTermin.Zacetek);
                Assert.AreEqual(
                    primer == "Odpovedan", shranjenTermin.Odpovedan);

                return;
            }

            var spored = await client.GetAsync("/api/termin");

            Assert.AreEqual(HttpStatusCode.OK, spored.StatusCode);

            using var json = JsonDocument.Parse(
                await spored.Content.ReadAsStringAsync());

            var prikazanTermin = json.RootElement.EnumerateArray()
                .Single(t => t.GetProperty("id").GetInt32() == termin.Id);

            if (metoda == "PUT")
            {
                Assert.AreEqual(datum, shranjenTermin.Zacetek);
                Assert.AreEqual(
                    datum,
                    prikazanTermin.GetProperty("zacetek").GetDateTime());

                Assert.IsFalse(shranjenTermin.Odpovedan);
            }
            else
            {
                Assert.IsTrue(shranjenTermin.Odpovedan);
                Assert.IsTrue(
                    prikazanTermin.GetProperty("odpovedan").GetBoolean());

                Assert.IsFalse(await baza.ZacasneRezervacije.AnyAsync(
                    r => r.TerminId == termin.Id));

                var termini = await client.GetAsync(
                    $"/api/termin/predstava/{predstava.Id}");

                Assert.AreEqual(HttpStatusCode.OK, termini.StatusCode);

                using var seznam = JsonDocument.Parse(
                    await termini.Content.ReadAsStringAsync());

                Assert.AreEqual(0, seznam.RootElement.GetArrayLength());

                var izbira = await client.GetAsync(
                    $"/api/termin/{termin.Id}/izbira");

                Assert.AreEqual(HttpStatusCode.Conflict, izbira.StatusCode);

                var dvorana = await client.GetAsync(
                    $"/api/termin/{termin.Id}/dvorana");

                Assert.AreEqual(HttpStatusCode.Conflict, dvorana.StatusCode);

                var sedezi = new
                {
                    Sedezi = new[] { new { Vrsta = 1, Sedez = 1 } }
                };

                var rezervacija = await client.PostAsJsonAsync(
                    $"/api/termin/{termin.Id}/rezervacija", sedezi);

                Assert.AreEqual(
                    HttpStatusCode.Conflict, rezervacija.StatusCode);
            }
        }
        finally
        {
            if (File.Exists(potBaze))
            {
                File.Delete(potBaze);
            }
        }
    }
}