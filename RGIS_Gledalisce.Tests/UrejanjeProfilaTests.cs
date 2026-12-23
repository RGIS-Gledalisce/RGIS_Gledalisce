using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class UrejanjeProfilaTests
    {
        private BazaContext baza = null!;
        private PrijavaController controller = null!;
        private ServiceProvider storitve = null!;

        [TestInitialize]
        public async Task Pripravi()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseSqlite("Data Source=:memory:")
                .Options;
            baza = new BazaContext(options);
            await baza.Database.OpenConnectionAsync();
            await baza.Database.EnsureCreatedAsync();
            baza.Uporabniki.AddRange(
                new Uporabnik { Id = 1, Ime = "Ana", Priimek = "Kos", Email = "ana@example.com" },
                new Uporabnik { Id = 2, Ime = "Jan", Priimek = "Novak", Email = "jan@example.com" });
            await baza.SaveChangesAsync();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
            storitve = services.BuildServiceProvider();
            controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { RequestServices = storitve }
                }
            };
            Prijavi("1");
        }

        private void Prijavi(string id)
        {
            var identiteta = new ClaimsIdentity("Test");
            identiteta.AddClaim(new Claim(ClaimTypes.NameIdentifier, id));
            controller.HttpContext.User = new ClaimsPrincipal(identiteta);
        }

        [TestCleanup]
        public void Pocisti()
        {
            baza.Dispose();
            storitve.Dispose();
        }

        [TestMethod]
        [DataRow(" NOVA@Example.com ", "nova@example.com")]
        [DataRow("ana@example.com", "ana@example.com")]
        public async Task Test_UrediProfil_ShraniPodatke(string email, string pricakovanEmail)
        {
            var zahteva = new UrediProfilZahteva { Ime = " Eva ", Priimek = " Kralj ", Email = email };
            var rezultat = await controller.UrediProfil(zahteva);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            Assert.IsTrue(controller.Response.Headers.ContainsKey("Set-Cookie"));
            var uporabnik = await baza.Uporabniki.AsNoTracking().SingleAsync(u => u.Id == 1);
            Assert.AreEqual("Eva", uporabnik.Ime);
            Assert.AreEqual("Kralj", uporabnik.Priimek);
            Assert.AreEqual(pricakovanEmail, uporabnik.Email);
            var drugi = await baza.Uporabniki.AsNoTracking().SingleAsync(u => u.Id == 2);
            Assert.AreEqual("jan@example.com", drugi.Email);
        }

        [TestMethod]
        [DataRow(" ", "Kralj", "eva@example.com", 400)]
        [DataRow("Eva", "", "eva@example.com", 400)]
        [DataRow("Eva", "Kralj", " ", 400)]
        [DataRow("Eva", "Kralj", "napacen", 400)]
        [DataRow("Eva", "Kralj", " JAN@example.com ", 409)]
        public async Task Test_UrediProfil_ZavrneSpremembo(string ime, string priimek, string email, int status)
        {
            var zahteva = new UrediProfilZahteva { Ime = ime, Priimek = priimek, Email = email };
            var rezultat = (ObjectResult)await controller.UrediProfil(zahteva);

            Assert.AreEqual(status, rezultat.StatusCode);
            await PreveriPrvotnePodatke();
        }

        [TestMethod]
        [DataRow("neveljaven", 401)]
        [DataRow("0", 401)]
        [DataRow("99", 404)]
        public async Task Test_UrediProfil_NeveljavenUporabnik(string id, int status)
        {
            Prijavi(id);
            var zahteva = new UrediProfilZahteva { Ime = "Eva", Priimek = "Kralj", Email = "eva@example.com" };
            var rezultat = (StatusCodeResult)await controller.UrediProfil(zahteva);
            Assert.AreEqual(status, rezultat.StatusCode);
            await PreveriPrvotnePodatke();
        }

        [TestMethod]
        public async Task Test_UrediProfil_EmailZasedenMedShranjevanjem()
        {
            // Drugi uporabnik zasede naslov po preverjanju, tik pred zapisom.
            baza.SavingChanges += (_, _) => baza.Database.ExecuteSqlRaw(
                "UPDATE Uporabniki SET Email = 'eva@example.com' WHERE Id = 2");
            var zahteva = new UrediProfilZahteva { Ime = "Eva", Priimek = "Kralj", Email = "eva@example.com" };

            var rezultat = await controller.UrediProfil(zahteva);
            Assert.IsInstanceOfType<ConflictObjectResult>(rezultat);
            await PreveriPrvotnePodatke();
        }

        [TestMethod]
        public async Task Test_UrediProfil_DrugaNapakaBazeNiZasedenEmail()
        {
            baza.SavingChanges += (_, _) => throw new DbUpdateException("Napaka pri shranjevanju");
            var zahteva = new UrediProfilZahteva { Ime = "Eva", Priimek = "Kralj", Email = "eva@example.com" };

            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => controller.UrediProfil(zahteva));
            await PreveriPrvotnePodatke();
        }

        private async Task PreveriPrvotnePodatke()
        {
            var uporabnik = await baza.Uporabniki.AsNoTracking().SingleAsync(u => u.Id == 1);
            Assert.AreEqual("Ana", uporabnik.Ime);
            Assert.AreEqual("Kos", uporabnik.Priimek);
            Assert.AreEqual("ana@example.com", uporabnik.Email);
        }
    }
}
