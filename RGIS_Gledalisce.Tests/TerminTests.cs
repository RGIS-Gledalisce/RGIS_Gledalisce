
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
public class TerminTests
{
    [TestMethod]
    [DataRow("Administrator", 200)]
    [DataRow("Uporabnik", 403)]
    [DataRow("Gost", 401)]
    [DataRow("NeobstojecaPredstava", 404)]
    [DataRow("BrezDatuma", 400)]
    [DataRow("BrezUre", 400)]
    [DataRow("BrezDvorane", 400)]
    [DataRow("ZasedenaDvorana", 409)]
    [DataRow("DrugaDvorana", 200)]
    [DataRow("ProstaDvorana", 200)]
    [DataRow("Spored", 200)]
    public async Task Test_DodajanjeTermina(string primer, int status)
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

            var drugaPredstava = new Predstava
            {
                Ime = "Romeo in Julija",
                Opis = "Druga testna predstava",
                Zanr = "Drama",
                Reziser = "Test",
                Dolzina = 90,
                Zacetek = DateTime.Now.AddDays(10)
            };

            baza.Uporabniki.AddRange(uporabnik, administrator);
            baza.Predstave.AddRange(predstava, drugaPredstava);

            await baza.SaveChangesAsync();

            var options = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            };

            using var client = factory.CreateClient(options);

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

                Assert.AreEqual(
                    HttpStatusCode.OK, prijava.StatusCode);
            }

            int predstavaId = primer == "NeobstojecaPredstava"
                ? 99999
                : predstava.Id;

            DateTime datum = DateTime.Today.AddDays(15).AddHours(19);

            DateTime? zacetek = primer == "BrezDatuma"
                ? null
                : datum;

            string dvorana = primer == "DrugaDvorana"
                ? "Mala dvorana"
                : "Velika dvorana";

            bool obstojeciTermin = primer == "ZasedenaDvorana"
                || primer == "DrugaDvorana"
                || primer == "ProstaDvorana";

            if (obstojeciTermin)
            {
                baza.Termini.Add(new Termin
                {
                    PredstavaId = drugaPredstava.Id,
                    Zacetek = primer == "ProstaDvorana"
                        ? datum.AddHours(-2)
                        : datum.AddMinutes(-30),
                    Dvorana = "Velika dvorana"
                });

                await baza.SaveChangesAsync();
            }

            var rezultat = await client.PostAsJsonAsync(
                "/api/termin",
                new
                {
                    PredstavaId = predstavaId,
                    Zacetek = primer == "BrezUre"
                        ? "2026-12-20"
                        : zacetek?.ToString("yyyy-MM-ddTHH:mm:ss"),
                    Dvorana = primer == "BrezDvorane"
                        ? ""
                        : dvorana
                });

            Assert.AreEqual(status, (int)rezultat.StatusCode);

            if (status == 200)
            {
                var termin = await baza.Termini.SingleAsync(
                    t => t.PredstavaId == predstava.Id);

                Assert.AreEqual(predstava.Id, termin.PredstavaId);
                Assert.IsNotNull(zacetek);
                Assert.AreEqual(zacetek.GetValueOrDefault(), termin.Zacetek);
                Assert.AreEqual(dvorana, termin.Dvorana);

                // Kapaciteta je stevilo sedezev v dvorani (velika 66, mala 36).
                Assert.AreEqual(
                    dvorana == "Mala dvorana" ? 36 : 66,
                    termin.Kapaciteta);

                Assert.AreEqual(
                    obstojeciTermin ? 2 : 1,
                    await baza.Termini.CountAsync());

                if (primer == "Spored")
                {
                    using var obiskovalec = factory.CreateClient(options);

                    var spored = await obiskovalec.GetAsync("/api/termin");

                    Assert.AreEqual(
                        HttpStatusCode.OK, spored.StatusCode);

                    var vsebina = await spored.Content.ReadAsStringAsync();

                    using var json = JsonDocument.Parse(vsebina);

                    var termini = json.RootElement;

                    Assert.AreEqual(1, termini.GetArrayLength());

                    var prikazanTermin = termini[0];

                    Assert.AreEqual(
                        termin.Id,
                        prikazanTermin.GetProperty("id").GetInt32());

                    Assert.AreEqual(
                        predstava.Id,
                        prikazanTermin.GetProperty("predstavaId").GetInt32());

                    Assert.AreEqual(
                        "Hamlet",
                        prikazanTermin.GetProperty("ime").GetString());

                    Assert.AreEqual(
                        datum,
                        prikazanTermin.GetProperty("zacetek").GetDateTime());

                    Assert.AreEqual(
                        dvorana,
                        prikazanTermin.GetProperty("dvorana").GetString());
                }
            }
            else
            {
                Assert.AreEqual(
                    obstojeciTermin ? 1 : 0,
                    await baza.Termini.CountAsync());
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
