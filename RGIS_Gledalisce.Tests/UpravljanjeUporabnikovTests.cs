using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class UpravljanjeUporabnikovTests
{
    private string potBaze = null!;
    private WebApplicationFactory<Program> factory = null!;
    private HttpClient admin = null!;
    private HttpClient navaden = null!;
    private HttpClient gost = null!;
    private int uporabnikId;

    [TestInitialize]
    public async Task Priprava()
    {
        potBaze = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");

        factory = new WebApplicationFactory<Program>()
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

        using (var scope = factory.Services.CreateScope())
        {
            var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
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
            uporabnik.GesloHash = hasher.HashPassword(uporabnik, "Test123!");
            administrator.GesloHash = hasher.HashPassword(administrator, "Admin123!");

            baza.Uporabniki.AddRange(uporabnik, administrator);
            await baza.SaveChangesAsync();

            uporabnikId = uporabnik.Id;
        }

        var options = new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        };

        admin = factory.CreateClient(options);
        navaden = factory.CreateClient(options);
        gost = factory.CreateClient(options);

        var prijavaAdmina = await admin.PostAsJsonAsync("/api/prijava",
            new { Email = "admin@example.com", Geslo = "Admin123!" });

        var prijavaUporabnika = await navaden.PostAsJsonAsync("/api/prijava",
            new { Email = "test@example.com", Geslo = "Test123!" });

        Assert.AreEqual(HttpStatusCode.OK, prijavaAdmina.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, prijavaUporabnika.StatusCode);
    }

    [TestCleanup]
    public void Pospravi()
    {
        admin?.Dispose();
        navaden?.Dispose();
        gost?.Dispose();
        factory?.Dispose();

        if (File.Exists(potBaze))
            File.Delete(potBaze);
    }

    [TestMethod]
    public async Task Test_SeznamUporabnikov()
    {
        var odgovor = await admin.GetAsync("/api/uporabnik");
        Assert.AreEqual(HttpStatusCode.OK, odgovor.StatusCode);

        var seznam = await odgovor.Content.ReadFromJsonAsync<JsonElement>();
        Assert.AreEqual(2, seznam.GetArrayLength());

        foreach (var uporabnik in seznam.EnumerateArray())
        {
            Assert.IsFalse(uporabnik.TryGetProperty("gesloHash", out _));
            Assert.IsTrue(uporabnik.GetProperty("aktiven").GetBoolean());
        }
    }

    [TestMethod]
    public async Task Test_PodatkiUporabnika()
    {
        var odgovor = await admin.GetAsync($"/api/uporabnik/{uporabnikId}");
        Assert.AreEqual(HttpStatusCode.OK, odgovor.StatusCode);

        var uporabnik = await odgovor.Content.ReadFromJsonAsync<JsonElement>();

        Assert.AreEqual(uporabnikId, uporabnik.GetProperty("id").GetInt32());
        Assert.AreEqual("Test", uporabnik.GetProperty("ime").GetString());
        Assert.AreEqual("Uporabnik", uporabnik.GetProperty("priimek").GetString());
        Assert.AreEqual("test@example.com", uporabnik.GetProperty("email").GetString());
        Assert.AreEqual("Uporabnik", uporabnik.GetProperty("vloga").GetString());
        Assert.IsTrue(uporabnik.GetProperty("aktiven").GetBoolean());
        Assert.IsFalse(uporabnik.TryGetProperty("gesloHash", out _));
    }

    [TestMethod]
    public async Task Test_NeobstojecUporabnik()
    {
        var odgovor = await admin.GetAsync("/api/uporabnik/999999");
        Assert.AreEqual(HttpStatusCode.NotFound, odgovor.StatusCode);

        var deaktivacija = await admin.PutAsync(
            "/api/uporabnik/999999/deaktiviraj?potrditev=true", null);

        Assert.AreEqual(HttpStatusCode.NotFound, deaktivacija.StatusCode);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("?potrditev=false")]
    public async Task Test_DeaktivacijaBrezPotrditve(string parameter)
    {
        var odgovor = await admin.PutAsync(
            $"/api/uporabnik/{uporabnikId}/deaktiviraj{parameter}", null);

        Assert.AreEqual(HttpStatusCode.BadRequest, odgovor.StatusCode);

        using var scope = factory.Services.CreateScope();
        var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
        var uporabnik = await baza.Uporabniki.FindAsync(uporabnikId);

        Assert.IsNotNull(uporabnik);
        Assert.IsTrue(uporabnik.Aktiven);
    }

    [TestMethod]
    public async Task Test_Deaktivacija()
    {
        var odgovor = await admin.PutAsync(
            $"/api/uporabnik/{uporabnikId}/deaktiviraj?potrditev=true", null);

        Assert.AreEqual(HttpStatusCode.OK, odgovor.StatusCode);

        using var scope = factory.Services.CreateScope();
        var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();
        var uporabnik = await baza.Uporabniki.FindAsync(uporabnikId);

        Assert.IsNotNull(uporabnik);
        Assert.IsFalse(uporabnik.Aktiven);
    }

    [TestMethod]
    public async Task Test_DostopPoDeaktivaciji()
    {
        var profil = await navaden.GetAsync("/api/prijava/profil");
        Assert.AreEqual(HttpStatusCode.OK, profil.StatusCode);

        var deaktivacija = await admin.PutAsync(
            $"/api/uporabnik/{uporabnikId}/deaktiviraj?potrditev=true", null);

        Assert.AreEqual(HttpStatusCode.OK, deaktivacija.StatusCode);

        var dostop = await navaden.GetAsync("/api/prijava/profil");
        Assert.AreEqual(HttpStatusCode.Unauthorized, dostop.StatusCode);

        var prijava = await gost.PostAsJsonAsync("/api/prijava",
            new { Email = "test@example.com", Geslo = "Test123!" });

        Assert.AreEqual(HttpStatusCode.Unauthorized, prijava.StatusCode);
    }

    [TestMethod]
    [DataRow(true, 403)]
    [DataRow(false, 401)]
    public async Task Test_Avtorizacija(bool prijavljen, int status)
    {
        var client = prijavljen ? navaden : gost;

        var seznam = await client.GetAsync("/api/uporabnik");
        var podatki = await client.GetAsync($"/api/uporabnik/{uporabnikId}");
        var deaktivacija = await client.PutAsync(
            $"/api/uporabnik/{uporabnikId}/deaktiviraj?potrditev=true", null);

        Assert.AreEqual(status, (int)seznam.StatusCode);
        Assert.AreEqual(status, (int)podatki.StatusCode);
        Assert.AreEqual(status, (int)deaktivacija.StatusCode);
    }
}