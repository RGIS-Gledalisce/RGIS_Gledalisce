using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class DvoranaSedeziTests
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

    // Ustvari predstavo in termin; postavitev dvoran pride iz seeda (HasData).
    private static async Task<Termin> PripraviTermin(
        BazaContext baza, string dvorana, bool pretekel)
    {
        var predstava = new Predstava
        {
            Ime = "Hamlet",
            Opis = "Testna predstava",
            Zanr = "Drama",
            Reziser = "Test",
            Dolzina = 120,
            Zacetek = DateTime.Now.AddDays(10)
        };

        baza.Predstave.Add(predstava);
        await baza.SaveChangesAsync();

        var termin = new Termin
        {
            PredstavaId = predstava.Id,
            Zacetek = pretekel
                ? DateTime.Today.AddDays(-3).AddHours(19)
                : DateTime.Today.AddDays(5).AddHours(19),
            Dvorana = dvorana,
            Kapaciteta = 100,
            ProdaneKarte = 0
        };

        baza.Termini.Add(termin);
        await baza.SaveChangesAsync();

        // Sedez 5 v vrsti 2 je ze zaseden.
        baza.ZasedeniSedezi.Add(new ZasedenSedez
        {
            TerminId = termin.Id,
            Vrsta = 2,
            Sedez = 5
        });

        await baza.SaveChangesAsync();

        return termin;
    }

    [TestMethod]
    [DataRow("VelikaDvorana", 200)]
    [DataRow("MalaDvorana", 200)]
    [DataRow("NeobstojecTermin", 404)]
    [DataRow("NeznanaDvorana", 404)]
    public async Task Test_PrikazDvorane(string primer, int status)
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

            string dvorana = primer switch
            {
                "MalaDvorana" => "Mala dvorana",
                "NeznanaDvorana" => "Neznana dvorana",
                _ => "Velika dvorana"
            };

            var termin = await PripraviTermin(baza, dvorana, false);

            int terminId = primer == "NeobstojecTermin"
                ? 99999
                : termin.Id;

            using var client = factory.CreateClient(options);

            var odgovor = await client.GetAsync(
                $"/api/termin/{terminId}/dvorana");

            Assert.AreEqual(status, (int)odgovor.StatusCode);

            if (status != 200)
            {
                return;
            }

            var vsebina = await odgovor.Content.ReadAsStringAsync();
            using var json = JsonDocument.Parse(vsebina);
            var vrste = json.RootElement.GetProperty("vrste");

            if (primer == "VelikaDvorana")
            {
                // Velika dvorana: 5 vrst z razlicnim stevilom sedezev.
                Assert.AreEqual(5, vrste.GetArrayLength());

                int[] pricakovano = { 10, 12, 14, 14, 16 };

                for (int i = 0; i < pricakovano.Length; i++)
                {
                    Assert.AreEqual(
                        i + 1,
                        vrste[i].GetProperty("vrsta").GetInt32());
                    Assert.AreEqual(
                        pricakovano[i],
                        vrste[i].GetProperty("sedezi").GetArrayLength());
                }

                // Sedezi so ostevilceni od 1 naprej.
                var vrsta2 = vrste[1].GetProperty("sedezi");

                Assert.AreEqual(
                    1, vrsta2[0].GetProperty("stevilka").GetInt32());

                // Sedez 5 v vrsti 2 je zaseden, sedez 4 ni.
                Assert.IsTrue(
                    vrsta2[4].GetProperty("zaseden").GetBoolean());
                Assert.IsFalse(
                    vrsta2[3].GetProperty("zaseden").GetBoolean());
            }
            else
            {
                // Mala dvorana: 4 vrste (8, 8, 10, 10).
                Assert.AreEqual(4, vrste.GetArrayLength());
                Assert.AreEqual(
                    8, vrste[0].GetProperty("sedezi").GetArrayLength());
                Assert.AreEqual(
                    10, vrste[3].GetProperty("sedezi").GetArrayLength());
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
