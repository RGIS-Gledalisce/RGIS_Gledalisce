using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class IzbiraTerminaTests
{
    private static readonly WebApplicationFactoryClientOptions options =
        new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        };

    private static WebApplicationFactory<Program> UstvariFactory(string potBaze)
    {
        return new WebApplicationFactory<Program>()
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
    }

    private static Predstava NovaPredstava()
    {
        return new Predstava
        {
            Ime = "Hamlet",
            Opis = "Testna predstava",
            Zanr = "Drama",
            Reziser = "Test",
            Dolzina = 120,
            Zacetek = DateTime.Now.AddDays(10)
        };
    }

    [TestMethod]
    public async Task Test_PrikazTerminovPredstave()
    {
        string potBaze = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid() + ".db");

        try
        {
            using var factory = UstvariFactory(potBaze);
            using var scope = factory.Services.CreateScope();

            var baza = scope.ServiceProvider
                .GetRequiredService<BazaContext>();

            await baza.Database.EnsureCreatedAsync();

            var predstava = NovaPredstava();
            baza.Predstave.Add(predstava);
            await baza.SaveChangesAsync();

            DateTime prviTermin = DateTime.Today.AddDays(5).AddHours(19);
            DateTime drugiTermin = DateTime.Today.AddDays(12).AddHours(19);
            DateTime pretekliTermin = DateTime.Today.AddDays(-3).AddHours(19);

            baza.Termini.AddRange(
                new Termin
                {
                    PredstavaId = predstava.Id,
                    Zacetek = drugiTermin,
                    Dvorana = "Velika dvorana",
                    Kapaciteta = 100,
                    ProdaneKarte = 100
                },
                new Termin
                {
                    PredstavaId = predstava.Id,
                    Zacetek = prviTermin,
                    Dvorana = "Mala dvorana",
                    Kapaciteta = 100,
                    ProdaneKarte = 20
                },
                new Termin
                {
                    PredstavaId = predstava.Id,
                    Zacetek = pretekliTermin,
                    Dvorana = "Velika dvorana",
                    Kapaciteta = 100,
                    ProdaneKarte = 0
                });

            await baza.SaveChangesAsync();

            using var client = factory.CreateClient(options);

            var odgovor = await client.GetAsync(
                $"/api/termin/predstava/{predstava.Id}");

            Assert.AreEqual(HttpStatusCode.OK, odgovor.StatusCode);

            var vsebina = await odgovor.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(vsebina);
            var termini = json.RootElement;

            // Pretekli termin se ne prikaze, zato sta samo 2.
            Assert.AreEqual(2, termini.GetArrayLength());

            // Prvi termin: prost, urejen po datumu.
            Assert.AreEqual(
                prviTermin,
                termini[0].GetProperty("zacetek").GetDateTime());
            Assert.AreEqual(
                "Hamlet",
                termini[0].GetProperty("ime").GetString());
            Assert.AreEqual(
                80,
                termini[0].GetProperty("prostaMesta").GetInt32());
            Assert.IsFalse(
                termini[0].GetProperty("razprodan").GetBoolean());

            // Drugi termin: razprodan.
            Assert.AreEqual(
                drugiTermin,
                termini[1].GetProperty("zacetek").GetDateTime());
            Assert.IsTrue(
                termini[1].GetProperty("razprodan").GetBoolean());
        }
        finally
        {
            if (File.Exists(potBaze))
            {
                File.Delete(potBaze);
            }
        }
    }

    [TestMethod]
    public async Task Test_PrikazTerminovNeobstojecePredstave()
    {
        string potBaze = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid() + ".db");

        try
        {
            using var factory = UstvariFactory(potBaze);
            using var scope = factory.Services.CreateScope();

            var baza = scope.ServiceProvider
                .GetRequiredService<BazaContext>();

            await baza.Database.EnsureCreatedAsync();

            using var client = factory.CreateClient(options);

            var odgovor = await client.GetAsync(
                "/api/termin/predstava/99999");

            Assert.AreEqual(HttpStatusCode.NotFound, odgovor.StatusCode);
        }
        finally
        {
            if (File.Exists(potBaze))
            {
                File.Delete(potBaze);
            }
        }
    }

    [TestMethod]
    [DataRow("Prihodnji", 200)]
    [DataRow("Pretekli", 400)]
    [DataRow("Razprodan", 409)]
    [DataRow("Neobstojec", 404)]
    public async Task Test_IzbiraTermina(string primer, int status)
    {
        string potBaze = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid() + ".db");

        try
        {
            using var factory = UstvariFactory(potBaze);
            using var scope = factory.Services.CreateScope();

            var baza = scope.ServiceProvider
                .GetRequiredService<BazaContext>();

            await baza.Database.EnsureCreatedAsync();

            var predstava = NovaPredstava();
            baza.Predstave.Add(predstava);
            await baza.SaveChangesAsync();

            var termin = new Termin
            {
                PredstavaId = predstava.Id,
                Zacetek = primer == "Pretekli"
                    ? DateTime.Today.AddDays(-3).AddHours(19)
                    : DateTime.Today.AddDays(5).AddHours(19),
                Dvorana = "Velika dvorana",
                Kapaciteta = 100,
                ProdaneKarte = primer == "Razprodan" ? 100 : 20
            };

            baza.Termini.Add(termin);
            await baza.SaveChangesAsync();

            int terminId = primer == "Neobstojec"
                ? 99999
                : termin.Id;

            using var client = factory.CreateClient(options);

            var odgovor = await client.GetAsync(
                $"/api/termin/{terminId}/izbira");

            Assert.AreEqual(status, (int)odgovor.StatusCode);

            if (status == 200)
            {
                var vsebina = await odgovor.Content.ReadAsStringAsync();
                using var json = JsonDocument.Parse(vsebina);
                var izbran = json.RootElement;

                Assert.AreEqual(
                    termin.Id,
                    izbran.GetProperty("id").GetInt32());
                Assert.AreEqual(
                    "Hamlet",
                    izbran.GetProperty("ime").GetString());
                Assert.AreEqual(
                    80,
                    izbran.GetProperty("prostaMesta").GetInt32());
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