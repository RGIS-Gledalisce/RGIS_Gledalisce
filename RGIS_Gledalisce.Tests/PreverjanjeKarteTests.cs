using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class PreverjanjeKarteTests
{
    private static readonly WebApplicationFactoryClientOptions options =
        new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        };

    private sealed class Okolje : IDisposable
    {
        public required string PotBaze { get; init; }
        public required WebApplicationFactory<Program> Factory { get; init; }
        public required IServiceScope Scope { get; init; }
        public required BazaContext Baza { get; init; }
        public required KupljenaKarta Veljavna { get; init; }
        public required KupljenaKarta Druga { get; init; }
        public required KupljenaKarta Preklicana { get; init; }

        public void Dispose()
        {
            Scope.Dispose();
            Factory.Dispose();

            if (File.Exists(PotBaze))
            {
                File.Delete(PotBaze);
            }
        }
    }

    private static async Task<Okolje> Pripravi()
    {
        string potBaze = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");

        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((context, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = $"Data Source={potBaze};Pooling=False"
                    });
                });
            });

        var scope = factory.Services.CreateScope();
        var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
        await baza.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<Uporabnik>();

        var kupec = new Uporabnik { Ime = "Ana", Priimek = "Kupec", Email = "ana@example.com", Vloga = "Uporabnik" };
        var administrator = new Uporabnik { Ime = "Test", Priimek = "Admin", Email = "admin@example.com", Vloga = "Administrator" };

        kupec.GesloHash = hasher.HashPassword(kupec, "Test123!");
        administrator.GesloHash = hasher.HashPassword(administrator, "Admin123!");

        var predstava = new Predstava { Ime = "Hamlet", Dolzina = 120, Cena = 20m, Zacetek = DateTime.Now };

        baza.Uporabniki.AddRange(kupec, administrator);
        baza.Predstave.Add(predstava);
        await baza.SaveChangesAsync();

        var termin = new Termin
        {
            PredstavaId = predstava.Id,
            Zacetek = DateTime.Today.AddHours(19),
            Dvorana = "Velika dvorana"
        };

        baza.Termini.Add(termin);
        await baza.SaveChangesAsync();

        KupljenaKarta Karta(int sedez, bool preklicana = false) => new()
        {
            TerminId = termin.Id,
            ImePredstave = predstava.Ime,
            Zacetek = termin.Zacetek,
            Dvorana = termin.Dvorana,
            Vrsta = 2,
            Sedez = sedez,
            Cena = 20m,
            Preklicana = preklicana
        };

        var veljavna = Karta(1);
        var druga = Karta(2);
        var preklicanaKarta = Karta(3, preklicana: true);

        baza.Nakupi.Add(new Nakup
        {
            UporabnikId = kupec.Id,
            DatumNakupa = DateTime.Now.AddDays(-1),
            Skupaj = 60m,
            Karte = { veljavna, druga, preklicanaKarta }
        });

        await baza.SaveChangesAsync();

        return new Okolje
        {
            PotBaze = potBaze,
            Factory = factory,
            Scope = scope,
            Baza = baza,
            Veljavna = veljavna,
            Druga = druga,
            Preklicana = preklicanaKarta
        };
    }

    private static async Task<HttpClient> Prijavi(Okolje okolje, string? vloga)
    {
        var client = okolje.Factory.CreateClient(options);

        if (vloga != null)
        {
            var prijava = await client.PostAsJsonAsync("/api/prijava", vloga == "Administrator"
                ? new { Email = "admin@example.com", Geslo = "Admin123!" }
                : new { Email = "ana@example.com", Geslo = "Test123!" });

            Assert.AreEqual(HttpStatusCode.OK, prijava.StatusCode);
        }

        return client;
    }

    private static async Task<(HttpStatusCode Status, JsonElement Odgovor)> Preveri(
        HttpClient client, string? koda)
    {
        var odgovor = await client.PostAsJsonAsync("/api/karte/preveri", new { Koda = koda });
        string vsebina = await odgovor.Content.ReadAsStringAsync();

        return (odgovor.StatusCode,
            string.IsNullOrEmpty(vsebina) ? default : JsonDocument.Parse(vsebina).RootElement.Clone());
    }

    private static async Task<DateTime?> UporabljenaOb(Okolje okolje, int kartaId)
    {
        okolje.Baza.ChangeTracker.Clear();

        return (await okolje.Baza.KupljeneKarte.SingleAsync(k => k.Id == kartaId)).UporabljenaOb;
    }

    [TestMethod]
    public async Task Test_Preverjanje_VeljavnaKarta()
    {
        using var okolje = await Pripravi();
        using var admin = await Prijavi(okolje, "Administrator");

        // Administrator vnese kodo (tudi z malimi crkami in presledki).
        var (status, odgovor) = await Preveri(admin, " " + okolje.Veljavna.Koda.ToLowerInvariant() + " ");

        Assert.AreEqual(HttpStatusCode.OK, status);
        Assert.IsTrue(odgovor.GetProperty("veljavna").GetBoolean());

        var karta = odgovor.GetProperty("karta");
        Assert.AreEqual(okolje.Veljavna.Id, karta.GetProperty("id").GetInt32());
        Assert.AreEqual("Hamlet", karta.GetProperty("predstava").GetString());
        Assert.AreEqual(2, karta.GetProperty("vrsta").GetInt32());
        Assert.AreEqual(1, karta.GetProperty("sedez").GetInt32());

        // Karta je oznacena kot uporabljena, druga karta pa ne.
        Assert.IsNotNull(await UporabljenaOb(okolje, okolje.Veljavna.Id));
        Assert.IsNull(await UporabljenaOb(okolje, okolje.Druga.Id));
    }

    [TestMethod]
    public async Task Test_Preverjanje_PonovnaUporaba()
    {
        using var okolje = await Pripravi();
        using var admin = await Prijavi(okolje, "Administrator");

        var (prvic, _) = await Preveri(admin, okolje.Veljavna.Koda);
        Assert.AreEqual(HttpStatusCode.OK, prvic);

        DateTime? casVstopa = await UporabljenaOb(okolje, okolje.Veljavna.Id);

        var (drugic, odgovor) = await Preveri(admin, okolje.Veljavna.Koda);

        Assert.AreEqual(HttpStatusCode.Conflict, drugic);
        Assert.IsFalse(odgovor.GetProperty("veljavna").GetBoolean());
        StringAssert.Contains(odgovor.GetProperty("sporocilo").GetString(), "uporabljena");

        // Cas prvega vstopa se ne spremeni.
        Assert.AreEqual(casVstopa, await UporabljenaOb(okolje, okolje.Veljavna.Id));
    }

    [TestMethod]
    [DataRow("NEOBSTOJECAKODA123", HttpStatusCode.NotFound)]
    [DataRow("", HttpStatusCode.BadRequest)]
    [DataRow(null, HttpStatusCode.BadRequest)]
    public async Task Test_Preverjanje_NeveljavnaKoda(string? koda, HttpStatusCode pricakovano)
    {
        using var okolje = await Pripravi();
        using var admin = await Prijavi(okolje, "Administrator");

        var (status, odgovor) = await Preveri(admin, koda);

        Assert.AreEqual(pricakovano, status);
        Assert.IsFalse(odgovor.GetProperty("veljavna").GetBoolean());
        Assert.AreEqual(0, await okolje.Baza.KupljeneKarte.CountAsync(k => k.UporabljenaOb != null));
    }

    [TestMethod]
    public async Task Test_Preverjanje_PreklicanaKarta()
    {
        using var okolje = await Pripravi();
        using var admin = await Prijavi(okolje, "Administrator");

        var (status, odgovor) = await Preveri(admin, okolje.Preklicana.Koda);

        Assert.AreEqual(HttpStatusCode.Conflict, status);
        Assert.IsFalse(odgovor.GetProperty("veljavna").GetBoolean());
        StringAssert.Contains(odgovor.GetProperty("sporocilo").GetString(), "preklicana");
        Assert.IsNull(await UporabljenaOb(okolje, okolje.Preklicana.Id));
    }

    [TestMethod]
    [DataRow("Uporabnik", HttpStatusCode.Forbidden)]
    [DataRow(null, HttpStatusCode.Unauthorized)]
    public async Task Test_Preverjanje_BrezAdministratorskihPravic(string? vloga, HttpStatusCode pricakovano)
    {
        using var okolje = await Pripravi();
        using var client = await Prijavi(okolje, vloga);

        // Tudi lastnik karte je ne more sam oznaciti kot uporabljene.
        var (status, _) = await Preveri(client, okolje.Veljavna.Koda);

        Assert.AreEqual(pricakovano, status);
        Assert.IsNull(await UporabljenaOb(okolje, okolje.Veljavna.Id));
    }
}
