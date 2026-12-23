using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class AvtorizacijaTests
{
    [TestMethod]
    [DataRow("POST")]
    [DataRow("PUT")]
    [DataRow("DELETE")]
    public async Task Test_Avtorizacija_Dostop(string metoda)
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
                Zacetek = new DateTime(2026, 12, 15, 19, 0, 0)
            };

            baza.Uporabniki.AddRange(uporabnik, administrator);
            baza.Predstave.Add(predstava);

            await baza.SaveChangesAsync();

            var options = new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            };

            using var gost = factory.CreateClient(options);
            using var navaden = factory.CreateClient(options);
            using var admin = factory.CreateClient(options);

            var prijavaUporabnika = await navaden.PostAsJsonAsync(
                "/api/prijava",
                new
                {
                    Email = "test@example.com",
                    Geslo = "Test123!"
                });

            Assert.AreEqual(
                HttpStatusCode.OK, prijavaUporabnika.StatusCode);

            var prijavaAdmina = await admin.PostAsJsonAsync(
                "/api/prijava",
                new
                {
                    Email = "admin@example.com",
                    Geslo = "Admin123!"
                });

            Assert.AreEqual(
                HttpStatusCode.OK, prijavaAdmina.StatusCode);

            var rezultatGosta = await PosljiZahtevo(
                gost, metoda, predstava.Id);

            Assert.AreEqual(
                HttpStatusCode.Unauthorized,
                rezultatGosta.StatusCode);

            var rezultatUporabnika = await PosljiZahtevo(
                navaden, metoda, predstava.Id);

            Assert.AreEqual(
                HttpStatusCode.Forbidden,
                rezultatUporabnika.StatusCode);

            var rezultatAdmina = await PosljiZahtevo(
                admin, metoda, predstava.Id);

            Assert.AreEqual(
                HttpStatusCode.OK,
                rezultatAdmina.StatusCode);
        }
        finally
        {
            if (File.Exists(potBaze))
            {
                File.Delete(potBaze);
            }
        }
    }

    private static async Task<HttpResponseMessage> PosljiZahtevo(
        HttpClient client, string metoda, int id)
    {
        string naslov = metoda == "POST"
            ? "/api/predstava"
            : $"/api/predstava/{id}";

        using var zahteva = new HttpRequestMessage(
            new HttpMethod(metoda), naslov);

        if (metoda != "DELETE")
        {
            zahteva.Content = JsonContent.Create(new
            {
                Ime = "Hamlet",
                Opis = "Testna predstava",
                Zanr = "Drama",
                Reziser = "Test",
                Dolzina = 120,
                Zacetek = new DateTime(2026, 12, 15, 19, 0, 0)
            });
        }

        return await client.SendAsync(zahteva);
    }
}