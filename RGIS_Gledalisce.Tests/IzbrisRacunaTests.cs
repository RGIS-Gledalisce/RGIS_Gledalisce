using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests
{
    [TestClass]
    public class IzbrisRacunaTests
    {
        private BazaContext baza = null!;
        private PrijavaController controller = null!;

        [TestInitialize]
        public async Task Pripravi()
        {
            var options = new DbContextOptionsBuilder<BazaContext>()
                .UseSqlite("Data Source=:memory:;Foreign Keys=True")
                .Options;
            baza = new BazaContext(options);
            await baza.Database.OpenConnectionAsync();
            await baza.Database.EnsureCreatedAsync();
            baza.Uporabniki.AddRange(
                new Uporabnik { Id = 1, Ime = "Ana", Priimek = "Kos", Email = "ana@example.com" },
                new Uporabnik { Id = 2, Ime = "Jan", Priimek = "Novak", Email = "jan@example.com" });
            await baza.SaveChangesAsync();

            controller = new PrijavaController(baza)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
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
        }

        [TestMethod]
        public async Task Test_IzbrisiRacun_BrezPotrditve()
        {
            Prijavi("1");
            var rezultat = await controller.IzbrisiRacun();

            Assert.IsInstanceOfType<BadRequestObjectResult>(rezultat);
            Assert.AreEqual(2, await baza.Uporabniki.CountAsync());
        }

        [TestMethod]
        public async Task Test_IzbrisiRacun_Preklic()
        {
            Prijavi("1");
            var rezultat = await controller.IzbrisiRacun(false);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            var ana = await baza.Uporabniki.AsNoTracking().SingleAsync(u => u.Id == 1);
            Assert.AreEqual("Ana", ana.Ime);
            Assert.AreEqual("Kos", ana.Priimek);
            Assert.AreEqual("ana@example.com", ana.Email);
            Assert.IsTrue(ana.Aktiven);
            Assert.IsFalse(controller.Response.Headers.ContainsKey("Set-Cookie"));
        }

        [TestMethod]
        [DataRow(null, 401)]
        [DataRow("napacen", 401)]
        [DataRow("0", 401)]
        [DataRow("99", 404)]
        public async Task Test_IzbrisiRacun_NeveljavenUporabnik(string? id, int status)
        {
            if (id != null)
            {
                Prijavi(id);
            }

            var rezultat = (StatusCodeResult)await controller.IzbrisiRacun(true);
            Assert.AreEqual(status, rezultat.StatusCode);
            Assert.AreEqual(2, await baza.Uporabniki.CountAsync());
        }

        [TestMethod]
        public async Task Test_IzbrisiRacun_IzbriseSamoSvojRacunInRezervacije()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
            using var provider = services.BuildServiceProvider();
            controller.HttpContext.RequestServices = provider;
            Prijavi("1");

            baza.Predstave.Add(new Predstava { Id = 1, Ime = "Hamlet" });
            baza.Termini.Add(new Termin { Id = 1, PredstavaId = 1, Zacetek = DateTime.UtcNow.AddDays(1) });
            var potek = DateTime.UtcNow.AddMinutes(10);
            baza.ZacasneRezervacije.AddRange(
                new ZacasnaRezervacija { TerminId = 1, UporabnikId = 1, Vrsta = 1, Sedez = 1, PotekaOb = potek },
                new ZacasnaRezervacija { TerminId = 1, UporabnikId = 2, Vrsta = 1, Sedez = 2, PotekaOb = potek });
            await baza.SaveChangesAsync();
            // Rezervacije naj odstrani baza, kot pri dejanski zahtevi za izbris.
            baza.ChangeTracker.Clear();

            var rezultat = await controller.IzbrisiRacun(true);

            Assert.IsInstanceOfType<OkObjectResult>(rezultat);
            Assert.IsTrue(controller.Response.Headers.ContainsKey("Set-Cookie"));
            var preostali = await baza.Uporabniki.SingleAsync();
            Assert.AreEqual("jan@example.com", preostali.Email);
            var rezervacija = await baza.ZacasneRezervacije.SingleAsync();
            Assert.AreEqual(2, rezervacija.UporabnikId);
            Assert.AreEqual(2, rezervacija.Sedez);
        }
    }
}
