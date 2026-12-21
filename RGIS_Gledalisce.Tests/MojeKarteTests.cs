using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class MojeKarteTests
{
    private static BazaContext UstvariBazo()
    {
        var options = new DbContextOptionsBuilder<BazaContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new BazaContext(options);
    }

    private static KarteController UstvariController(BazaContext baza, int? uporabnikId)
    {
        var identiteta = uporabnikId == null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, uporabnikId.Value.ToString()) },
                "TestAuth");

        return new KarteController(baza)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identiteta)
                }
            }
        };
    }

    // Ana ima 2 prihajajoci karti in 1 preteklo, Bor ima 1 prihajajoco karto.
    private static async Task<(Uporabnik Ana, Uporabnik Bor, Uporabnik Cene, KupljenaKarta BorovaKarta)>
        Pripravi(BazaContext baza)
    {
        var ana = new Uporabnik { Ime = "Ana", Email = "ana@test.si" };
        var bor = new Uporabnik { Ime = "Bor", Email = "bor@test.si" };
        var cene = new Uporabnik { Ime = "Cene", Email = "cene@test.si" };

        baza.Uporabniki.AddRange(ana, bor, cene);
        await baza.SaveChangesAsync();

        DateTime cez5Dni = DateTime.Today.AddDays(5).AddHours(19).AddMinutes(30);
        DateTime cez2Dni = DateTime.Today.AddDays(2).AddHours(20);
        DateTime pred3Dnevi = DateTime.Today.AddDays(-3).AddHours(19);

        baza.Nakupi.Add(new Nakup
        {
            UporabnikId = ana.Id,
            DatumNakupa = DateTime.Now.AddDays(-1),
            Skupaj = 45m,
            Karte =
            {
                Karta("Hamlet", cez5Dni, 3, 7, 20m),
                Karta("Cakajoc Godota", cez2Dni, 1, 2, 15m)
            }
        });

        baza.Nakupi.Add(new Nakup
        {
            UporabnikId = ana.Id,
            DatumNakupa = DateTime.Now.AddDays(-10),
            Skupaj = 10m,
            Karte = { Karta("Pretekla predstava", pred3Dnevi, 2, 4, 10m) }
        });

        var borovaKarta = Karta("Hamlet", cez5Dni, 3, 8, 20m);

        baza.Nakupi.Add(new Nakup
        {
            UporabnikId = bor.Id,
            DatumNakupa = DateTime.Now,
            Skupaj = 20m,
            Karte = { borovaKarta }
        });

        await baza.SaveChangesAsync();

        return (ana, bor, cene, borovaKarta);
    }

    private static KupljenaKarta Karta(
        string predstava, DateTime zacetek, int vrsta, int sedez, decimal cena)
    {
        return new KupljenaKarta
        {
            ImePredstave = predstava,
            Zacetek = zacetek,
            Dvorana = "Velika dvorana",
            Vrsta = vrsta,
            Sedez = sedez,
            Cena = cena
        };
    }

    private static int Status(IActionResult rezultat)
    {
        return rezultat switch
        {
            ObjectResult o => o.StatusCode ?? 200,
            StatusCodeResult s => s.StatusCode,
            ForbidResult => 403,
            _ => throw new AssertFailedException("Nepricakovan rezultat.")
        };
    }

    private static object? Lastnost(object objekt, string ime)
    {
        return objekt.GetType().GetProperty(ime)?.GetValue(objekt);
    }

    private static List<object> Karte(IActionResult rezultat)
    {
        var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

        return ((IEnumerable<object>)ok.Value!).ToList();
    }

    [TestMethod]
    public async Task Test_MojeKarte_SeznamPrihajajocihKart()
    {
        using var baza = UstvariBazo();
        var (ana, _, _, _) = await Pripravi(baza);

        var karte = Karte(await UstvariController(baza, ana.Id).MojeKarte());

        // Samo Anini prihajajoci karti, urejeni po zacetku predstave.
        Assert.AreEqual(2, karte.Count);
        Assert.AreEqual("Cakajoc Godota", Lastnost(karte[0], "Predstava"));
        Assert.AreEqual("Hamlet", Lastnost(karte[1], "Predstava"));
    }

    [TestMethod]
    public async Task Test_MojeKarte_PrikazPosamezneKarte()
    {
        using var baza = UstvariBazo();
        var (ana, _, _, _) = await Pripravi(baza);

        var karte = Karte(await UstvariController(baza, ana.Id).MojeKarte());
        var hamlet = karte[1];

        DateTime zacetek = DateTime.Today.AddDays(5).AddHours(19).AddMinutes(30);

        Assert.AreEqual("Hamlet", Lastnost(hamlet, "Predstava"));
        Assert.AreEqual(zacetek.ToString("yyyy-MM-dd"), Lastnost(hamlet, "Datum"));
        Assert.AreEqual("19:30", Lastnost(hamlet, "Ura"));
        Assert.AreEqual(3, Lastnost(hamlet, "Vrsta"));
        Assert.AreEqual(7, Lastnost(hamlet, "Sedez"));
        Assert.AreEqual("Velika dvorana", Lastnost(hamlet, "Dvorana"));
        Assert.AreEqual(20m, Lastnost(hamlet, "Cena"));
    }

    [TestMethod]
    public async Task Test_MojeKarte_PreteklePredstaveNisoVkljucene()
    {
        using var baza = UstvariBazo();
        var (ana, _, _, _) = await Pripravi(baza);

        var karte = Karte(await UstvariController(baza, ana.Id).MojeKarte());

        Assert.IsFalse(karte.Any(k =>
            (string?)Lastnost(k, "Predstava") == "Pretekla predstava"));
        Assert.IsTrue(karte.All(k =>
            (DateTime)Lastnost(k, "Zacetek")! > DateTime.Now));
    }

    [TestMethod]
    public async Task Test_MojeKarte_UporabnikBrezKart()
    {
        using var baza = UstvariBazo();
        var (_, _, cene, _) = await Pripravi(baza);

        var karte = Karte(await UstvariController(baza, cene.Id).MojeKarte());

        Assert.AreEqual(0, karte.Count);
    }

    [TestMethod]
    public async Task Test_MojeKarte_DostopDoKartDrugegaUporabnika()
    {
        using var baza = UstvariBazo();
        var (ana, bor, _, borovaKarta) = await Pripravi(baza);

        var controller = UstvariController(baza, ana.Id);

        // Seznam kart drugega uporabnika
        Assert.AreEqual(403, Status(await controller.MojeKarte(bor.Id)));

        // Posamezna karta drugega uporabnika
        Assert.AreEqual(403, Status(await controller.VrniKarto(borovaKarta.Id)));

        // Lastni seznam z lastnim id-jem je dovoljen
        Assert.AreEqual(200, Status(await controller.MojeKarte(ana.Id)));
    }

    [TestMethod]
    public async Task Test_MojeKarte_PrikazLastneKarte()
    {
        using var baza = UstvariBazo();
        var (_, bor, _, borovaKarta) = await Pripravi(baza);

        var controller = UstvariController(baza, bor.Id);

        var rezultat = await controller.VrniKarto(borovaKarta.Id);
        var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

        Assert.AreEqual(borovaKarta.Id, Lastnost(ok.Value!, "Id"));
        Assert.AreEqual(8, Lastnost(ok.Value!, "Sedez"));

        Assert.AreEqual(404, Status(await controller.VrniKarto(99999)));
    }

    [TestMethod]
    public async Task Test_MojeKarte_DostopBrezPrijave()
    {
        using var baza = UstvariBazo();
        var (_, _, _, borovaKarta) = await Pripravi(baza);

        var controller = UstvariController(baza, null);

        Assert.AreEqual(401, Status(await controller.MojeKarte()));
        Assert.AreEqual(401, Status(await controller.VrniKarto(borovaKarta.Id)));
    }
}
