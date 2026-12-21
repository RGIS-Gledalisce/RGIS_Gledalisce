using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class ObvestilaTerminaTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Test_ObvestilaKupcem(bool odpoved)
    {
        string potBaze = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid() + ".db");

        try
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");

                    builder.ConfigureAppConfiguration((context, config) =>
                    {
                        config.AddInMemoryCollection(
                            new Dictionary<string, string?>
                            {
                                ["ConnectionStrings:DefaultConnection"] =
                                    $"Data Source={potBaze};Pooling=False",
                                ["TestniPredalKljuc"] = "testni-kljuc-35"
                            });
                    });
                });

            using var scope = factory.Services.CreateScope();
            var baza = scope.ServiceProvider.GetRequiredService<BazaContext>();

            await baza.Database.EnsureCreatedAsync();

            Uporabnik NovUporabnik(string email, string vloga)
            {
                var uporabnik = new Uporabnik
                {
                    Ime = "Test",
                    Priimek = "Uporabnik",
                    Email = email,
                    Vloga = vloga
                };

                uporabnik.GesloHash = new PasswordHasher<Uporabnik>()
                    .HashPassword(uporabnik, "Test123!");

                return uporabnik;
            }

            var admin = NovUporabnik("admin@example.com", "Administrator");
            var kupec1 = NovUporabnik("kupec1@example.com", "Uporabnik");
            var kupec2 = NovUporabnik("kupec2@example.com", "Uporabnik");
            var drugiKupec = NovUporabnik("drugi@example.com", "Uporabnik");

            var predstava = new Predstava
            {
                Ime = "Hamlet",
                Opis = "Testna predstava",
                Zanr = "Drama",
                Reziser = "Test",
                Dolzina = 120,
                Zacetek = DateTime.Today.AddDays(10)
            };

            baza.Uporabniki.AddRange(admin, kupec1, kupec2, drugiKupec);
            baza.Predstave.Add(predstava);

            await baza.SaveChangesAsync();

            DateTime stariDatum = DateTime.Today.AddDays(15).AddHours(19);
            DateTime noviDatum = stariDatum.AddDays(1);

            var termin = new Termin
            {
                PredstavaId = predstava.Id,
                Zacetek = stariDatum,
                Dvorana = "Velika dvorana"
            };

            var drugiTermin = new Termin
            {
                PredstavaId = predstava.Id,
                Zacetek = stariDatum.AddDays(3),
                Dvorana = "Velika dvorana"
            };

            baza.Termini.AddRange(termin, drugiTermin);

            await baza.SaveChangesAsync();

            Nakup NovNakup(Uporabnik kupec, Termin t, int sedez, int stevilo)
            {
                var nakup = new Nakup
                {
                    UporabnikId = kupec.Id,
                    DatumNakupa = DateTime.Now,
                    Skupaj = 20 * stevilo
                };

                for (int i = 0; i < stevilo; i++)
                {
                    nakup.Karte.Add(new KupljenaKarta
                    {
                        TerminId = t.Id,
                        ImePredstave = predstava.Ime,
                        Zacetek = t.Zacetek,
                        Dvorana = t.Dvorana,
                        Vrsta = 1,
                        Sedez = sedez + i,
                        VrstaKarte = "redna",
                        Cena = 20
                    });
                }

                return nakup;
            }

            baza.Nakupi.AddRange(
                NovNakup(kupec1, termin, 1, 2),
                NovNakup(kupec2, termin, 3, 1),
                NovNakup(drugiKupec, drugiTermin, 1, 1));

            await baza.SaveChangesAsync();

            using var client = factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false,
                    BaseAddress = new Uri("https://localhost")
                });

            var prijava = await client.PostAsJsonAsync("/api/prijava",
                new { Email = admin.Email, Geslo = "Test123!" });

            Assert.AreEqual(HttpStatusCode.OK, prijava.StatusCode);

            async Task<HttpResponseMessage> Izvedi()
            {
                return odpoved
                    ? await client.DeleteAsync($"/api/termin/{termin.Id}")
                    : await client.PutAsJsonAsync($"/api/termin/{termin.Id}",
                        new { Zacetek = noviDatum.ToString("yyyy-MM-ddTHH:mm:ss") });
            }

            using var rezultat = await Izvedi();

            Assert.AreEqual(HttpStatusCode.OK, rezultat.StatusCode);

            using var ponovitev = await Izvedi();

            Assert.AreEqual(
                odpoved ? HttpStatusCode.Conflict : HttpStatusCode.OK,
                ponovitev.StatusCode);

            var brezKljuca = await client.GetAsync(
                $"/api/testni-predal/termini?email={kupec1.Email}");

            Assert.AreEqual(HttpStatusCode.Unauthorized, brezKljuca.StatusCode);

            client.DefaultRequestHeaders.Add(
                "X-Testni-Kljuc", "testni-kljuc-35");

            foreach (var kupec in new[] { kupec1, kupec2 })
            {
                var obvestila = await client.GetFromJsonAsync<
                    ObvestilniPredal.Sporocilo[]>(
                    $"/api/testni-predal/termini?email={kupec.Email}");

                Assert.IsNotNull(obvestila);
                Assert.AreEqual(1, obvestila.Length);
                Assert.AreEqual(kupec.Email, obvestila[0].Prejemnik);
                Assert.AreEqual(termin.Id, obvestila[0].TerminId);
                Assert.AreEqual(stariDatum, obvestila[0].StariZacetek);
                Assert.AreEqual(odpoved, obvestila[0].Odpovedan);
                Assert.AreEqual<DateTime?>(
                    odpoved ? null : noviDatum, obvestila[0].NoviZacetek);
            }

            var drugaObvestila = await client.GetFromJsonAsync<
                ObvestilniPredal.Sporocilo[]>(
                $"/api/testni-predal/termini?email={drugiKupec.Email}");

            Assert.IsNotNull(drugaObvestila);
            Assert.AreEqual(0, drugaObvestila.Length);

            baza.ChangeTracker.Clear();

            var karte = await baza.KupljeneKarte
                .Where(k => k.TerminId == termin.Id)
                .ToListAsync();

            Assert.AreEqual(3, karte.Count);

            foreach (var karta in karte)
            {
                Assert.AreEqual(odpoved, karta.Preklicana);
                Assert.AreEqual(odpoved ? stariDatum : noviDatum, karta.Zacetek);
                Assert.AreEqual(20m, karta.Cena);
            }

            var drugaKarta = await baza.KupljeneKarte.SingleAsync(
                k => k.TerminId == drugiTermin.Id);

            Assert.IsFalse(drugaKarta.Preklicana);
            Assert.AreEqual(drugiTermin.Zacetek, drugaKarta.Zacetek);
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