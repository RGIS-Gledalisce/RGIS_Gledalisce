using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class PotrditevNakupaTests
{
    private static BazaContext UstvariBazo()
    {
        var options = new DbContextOptionsBuilder<BazaContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        var baza = new BazaContext(options);
        baza.Database.OpenConnection();
        baza.Database.EnsureCreated();

        return baza;
    }

    private static T NastaviUporabnika<T>(T controller, int? uporabnikId)
        where T : ControllerBase
    {
        var identiteta = uporabnikId == null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, uporabnikId.Value.ToString()) },
                "TestAuth");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identiteta)
            }
        };

        return controller;
    }

    private static async Task<(Termin Termin, Uporabnik Ana, Uporabnik Bor)> Pripravi(BazaContext baza)
    {
        var predstava = new Predstava
        {
            Ime = "Hamlet",
            Opis = "Testna predstava",
            Zanr = "Drama",
            Reziser = "Test",
            Dolzina = 120,
            Cena = 20m,
            Zacetek = DateTime.Now.AddDays(5),
            Aktivna = true
        };

        var ana = new Uporabnik { Ime = "Ana", Priimek = "Test", Email = "ana@test.si", GesloHash = "x", Aktiven = true };
        var bor = new Uporabnik { Ime = "Bor", Priimek = "Test", Email = "bor@test.si", GesloHash = "x", Aktiven = true };

        baza.Predstave.Add(predstava);
        baza.Uporabniki.AddRange(ana, bor);
        await baza.SaveChangesAsync();

        var termin = new Termin
        {
            PredstavaId = predstava.Id,
            Zacetek = DateTime.Today.AddDays(5).AddHours(19).AddMinutes(30),
            Dvorana = "Velika dvorana"
        };

        baza.Termini.Add(termin);
        await baza.SaveChangesAsync();

        return (termin, ana, bor);
    }

    private static async Task Rezerviraj(BazaContext baza, int uporabnikId, int terminId,
        params (int Vrsta, int Sedez)[] sedezi)
    {
        var controller = NastaviUporabnika(new TerminController(baza), uporabnikId);

        var rezultat = await controller.ZacasnoRezerviraj(terminId, new IzbiraSedezevZahteva
        {
            Sedezi = sedezi.Select(s => new SedezZahteva { Vrsta = s.Vrsta, Sedez = s.Sedez }).ToList()
        });

        Assert.IsInstanceOfType<OkObjectResult>(rezultat);
    }

    private static PlaciloZahteva Placilo(string cvv = "123")
    {
        return new PlaciloZahteva
        {
            ImetnikKartice = "Testni uporabnik",
            StevilkaKartice = "4111111111111111",
            DatumVeljavnosti = DateTime.Now.AddYears(2).ToString("MM'/'yyyy"),
            Cvv = cvv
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

    private static JsonElement Podatki(IActionResult rezultat)
    {
        var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);
        return JsonSerializer.SerializeToElement(ok.Value!);
    }

    [TestMethod]
    public async Task Test_Potrditev_PovzetekPoUspesnemNakupu()
    {
        using var baza = UstvariBazo();
        var (termin, ana, _) = await Pripravi(baza);
        var predal = new PotrditveniPredal(TimeProvider.System);

        await Rezerviraj(baza, ana.Id, termin.Id, (3, 2), (3, 1));

        var rezultat = await NastaviUporabnika(new PlaciloController(baza, predal), ana.Id)
            .IzvediPlacilo(Placilo());

        var odgovor = Podatki(rezultat);
        var potrditev = odgovor.GetProperty("Potrditev");

        int nakupId = odgovor.GetProperty("NakupId").GetInt32();

        Assert.AreEqual(nakupId, potrditev.GetProperty("NakupId").GetInt32());
        Assert.AreEqual(
            $"N-{DateTime.Now:yyyyMMdd}-{nakupId:D6}",
            potrditev.GetProperty("StevilkaNakupa").GetString());
        Assert.AreEqual(
            odgovor.GetProperty("Skupaj").GetDecimal(),
            potrditev.GetProperty("Skupaj").GetDecimal());

        var karte = potrditev.GetProperty("Karte");
        Assert.AreEqual(2, karte.GetArrayLength());

        // Karte so urejene po vrsti in sedezu ter vsebujejo vse podatke.
        var prva = karte[0];
        Assert.AreEqual("Hamlet", prva.GetProperty("Predstava").GetString());
        Assert.AreEqual(termin.Zacetek.ToString("yyyy-MM-dd"), prva.GetProperty("Datum").GetString());
        Assert.AreEqual("19:30", prva.GetProperty("Ura").GetString());
        Assert.AreEqual(3, prva.GetProperty("Vrsta").GetInt32());
        Assert.AreEqual(1, prva.GetProperty("Sedez").GetInt32());
        Assert.AreEqual("redna", prva.GetProperty("VrstaKarte").GetString());
        Assert.AreEqual(2, karte[1].GetProperty("Sedez").GetInt32());

        Assert.IsTrue(odgovor.GetProperty("PotrditevPoslana").GetBoolean());
    }

    [TestMethod]
    public async Task Test_Potrditev_EPostaZEnakimPovzetkom()
    {
        using var baza = UstvariBazo();
        var (termin, ana, _) = await Pripravi(baza);
        var predal = new PotrditveniPredal(TimeProvider.System);

        await Rezerviraj(baza, ana.Id, termin.Id, (3, 1));

        var odgovor = Podatki(await NastaviUporabnika(new PlaciloController(baza, predal), ana.Id)
            .IzvediPlacilo(Placilo()));

        var potrditev = odgovor.GetProperty("Potrditev");
        string stevilka = potrditev.GetProperty("StevilkaNakupa").GetString()!;

        var sporocila = predal.Preberi("ANA@test.si ");
        Assert.AreEqual(1, sporocila.Count);

        var mail = sporocila[0];
        Assert.AreEqual("ana@test.si", mail.Prejemnik);
        Assert.AreEqual(stevilka, mail.StevilkaNakupa);
        Assert.AreEqual(odgovor.GetProperty("NakupId").GetInt32(), mail.NakupId);
        Assert.IsTrue(mail.Zadeva.Contains(stevilka));

        // E-posta vsebuje predstavo, termin, sedez, vrsto karte in znesek.
        StringAssert.Contains(mail.Besedilo, stevilka);
        StringAssert.Contains(mail.Besedilo, "Hamlet");
        StringAssert.Contains(mail.Besedilo, "ob 19:30");
        StringAssert.Contains(mail.Besedilo, "vrsta 3, sedez 1");
        StringAssert.Contains(mail.Besedilo, "redna");
        StringAssert.Contains(mail.Besedilo,
            "Skupaj: " + potrditev.GetProperty("Skupaj").GetDecimal().ToString("0.00",
                new System.Globalization.CultureInfo("sl-SI")) + " EUR");

        // Drug uporabnik ne prejme nicesar.
        Assert.AreEqual(0, predal.Preberi("bor@test.si").Count);
    }

    [TestMethod]
    [DataRow("NapacenCvv")]
    [DataRow("PraznaKosarica")]
    public async Task Test_Potrditev_NeuspesnoPlacilo(string primer)
    {
        using var baza = UstvariBazo();
        var (termin, ana, _) = await Pripravi(baza);
        var predal = new PotrditveniPredal(TimeProvider.System);

        if (primer != "PraznaKosarica")
        {
            await Rezerviraj(baza, ana.Id, termin.Id, (3, 1));
        }

        var rezultat = await NastaviUporabnika(new PlaciloController(baza, predal), ana.Id)
            .IzvediPlacilo(Placilo(primer == "NapacenCvv" ? "12" : "123"));

        // Potrditev se ne prikaze in e-posta ni poslana.
        Assert.AreEqual(400, Status(rezultat));
        Assert.AreEqual(0, predal.Preberi("ana@test.si").Count);
        Assert.AreEqual(0, await baza.Nakupi.CountAsync());
    }

    [TestMethod]
    public async Task Test_Potrditev_PonovenPrikaz()
    {
        using var baza = UstvariBazo();
        var (termin, ana, bor) = await Pripravi(baza);

        await Rezerviraj(baza, ana.Id, termin.Id, (3, 1), (3, 2));

        var placilo = Podatki(await NastaviUporabnika(new PlaciloController(baza), ana.Id)
            .IzvediPlacilo(Placilo()));

        int nakupId = placilo.GetProperty("NakupId").GetInt32();

        // Lastnik vidi enak povzetek kot po placilu.
        var potrditev = Podatki(await NastaviUporabnika(new NakupController(baza), ana.Id)
            .Potrditev(nakupId));

        Assert.AreEqual(
            placilo.GetProperty("Potrditev").GetProperty("StevilkaNakupa").GetString(),
            potrditev.GetProperty("StevilkaNakupa").GetString());
        Assert.AreEqual(2, potrditev.GetProperty("SteviloKart").GetInt32());

        // Drug uporabnik, neobstojec nakup in neprijavljen uporabnik.
        Assert.AreEqual(403, Status(await NastaviUporabnika(new NakupController(baza), bor.Id)
            .Potrditev(nakupId)));
        Assert.AreEqual(404, Status(await NastaviUporabnika(new NakupController(baza), ana.Id)
            .Potrditev(99999)));
        Assert.AreEqual(401, Status(await NastaviUporabnika(new NakupController(baza), null)
            .Potrditev(nakupId)));
    }
}
