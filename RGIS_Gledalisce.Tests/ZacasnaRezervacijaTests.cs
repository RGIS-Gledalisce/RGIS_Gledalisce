using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class ZacasnaRezervacijaTests
{
    private static BazaContext UstvariBazo()
    {
        var options = new DbContextOptionsBuilder<BazaContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var baza = new BazaContext(options);

        // Seed postavitve dvoran (HasData) se z InMemory zapise ob EnsureCreated.
        baza.Database.EnsureCreated();

        return baza;
    }

    private static TerminController UstvariController(BazaContext baza, int? uporabnikId)
    {
        var identiteta = uporabnikId == null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, uporabnikId.Value.ToString()) },
                "TestAuth");

        return new TerminController(baza)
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

    private static async Task<(Termin Termin, Uporabnik Prvi, Uporabnik Drugi)> Pripravi(
        BazaContext baza, bool pretekel = false)
    {
        var predstava = new Predstava
        {
            Ime = "Hamlet",
            Dolzina = 120,
            Zacetek = DateTime.Now.AddDays(10)
        };

        baza.Predstave.Add(predstava);

        var prvi = new Uporabnik { Ime = "Ana", Email = "ana@test.si" };
        var drugi = new Uporabnik { Ime = "Bor", Email = "bor@test.si" };

        baza.Uporabniki.AddRange(prvi, drugi);
        await baza.SaveChangesAsync();

        var termin = new Termin
        {
            PredstavaId = predstava.Id,
            Zacetek = pretekel
                ? DateTime.Today.AddDays(-3).AddHours(19)
                : DateTime.Today.AddDays(5).AddHours(19),
            Dvorana = "Velika dvorana"
        };

        baza.Termini.Add(termin);
        await baza.SaveChangesAsync();

        // Sedez 5 v vrsti 2 je ze prodan.
        baza.ZasedeniSedezi.Add(new ZasedenSedez { TerminId = termin.Id, Vrsta = 2, Sedez = 5 });
        await baza.SaveChangesAsync();

        return (termin, prvi, drugi);
    }

    private static IzbiraSedezevZahteva Sedezi(params (int Vrsta, int Sedez)[] sedezi)
    {
        return new IzbiraSedezevZahteva
        {
            Sedezi = sedezi
                .Select(s => new SedezZahteva { Vrsta = s.Vrsta, Sedez = s.Sedez })
                .ToList()
        };
    }

    private static int Status(IActionResult rezultat)
    {
        return rezultat switch
        {
            ObjectResult o => o.StatusCode ?? 200,
            StatusCodeResult s => s.StatusCode,
            _ => throw new AssertFailedException("Nepricakovan rezultat.")
        };
    }

    private static object? Lastnost(object objekt, string ime)
    {
        return objekt.GetType().GetProperty(ime)?.GetValue(objekt);
    }

    [TestMethod]
    public async Task Test_Rezervacija_Uspesna()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, _) = await Pripravi(baza);

        var controller = UstvariController(baza, prvi.Id);

        DateTime pred = DateTime.Now;
        var rezultat = await controller.ZacasnoRezerviraj(
            termin.Id, Sedezi((1, 1), (1, 2)));

        Assert.AreEqual(200, Status(rezultat));

        var rezervacije = await baza.ZacasneRezervacije.ToListAsync();
        Assert.AreEqual(2, rezervacije.Count);
        Assert.IsTrue(rezervacije.All(r => r.UporabnikId == prvi.Id));

        // Rezervacija velja TrajanjeMinut minut.
        foreach (var r in rezervacije)
        {
            Assert.IsTrue(r.PotekaOb >= pred.AddMinutes(ZacasnaRezervacija.TrajanjeMinut));
            Assert.IsTrue(r.PotekaOb <= DateTime.Now.AddMinutes(ZacasnaRezervacija.TrajanjeMinut));
        }

        // Rezervacija ne sme sedezev oznaciti kot prodanih.
        Assert.AreEqual(1, await baza.ZasedeniSedezi.CountAsync());
    }

    [TestMethod]
    public async Task Test_Rezervacija_DrugUporabnikNeMoreRezerviratiIstegaSedeza()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, drugi) = await Pripravi(baza);

        await UstvariController(baza, prvi.Id)
            .ZacasnoRezerviraj(termin.Id, Sedezi((1, 1)));

        var rezultat = await UstvariController(baza, drugi.Id)
            .ZacasnoRezerviraj(termin.Id, Sedezi((1, 1), (1, 3)));

        Assert.AreEqual(409, Status(rezultat));

        // Drugi uporabnik ni rezerviral nicesar.
        Assert.AreEqual(0, await baza.ZacasneRezervacije
            .CountAsync(r => r.UporabnikId == drugi.Id));
    }

    [TestMethod]
    public async Task Test_Rezervacija_PoteklaRezervacijaSprostiSedez()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, drugi) = await Pripravi(baza);

        baza.ZacasneRezervacije.Add(new ZacasnaRezervacija
        {
            TerminId = termin.Id,
            UporabnikId = prvi.Id,
            Vrsta = 1,
            Sedez = 1,
            PotekaOb = DateTime.Now.AddMinutes(-1)
        });
        await baza.SaveChangesAsync();

        var rezultat = await UstvariController(baza, drugi.Id)
            .ZacasnoRezerviraj(termin.Id, Sedezi((1, 1)));

        Assert.AreEqual(200, Status(rezultat));

        // Potekla rezervacija je pociscena, sedez ima zdaj drugi uporabnik.
        var rezervacija = await baza.ZacasneRezervacije.SingleAsync();
        Assert.AreEqual(drugi.Id, rezervacija.UporabnikId);
    }

    [TestMethod]
    public async Task Test_Rezervacija_NovaIzbiraNadomestiPrejsnjo()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, _) = await Pripravi(baza);

        var controller = UstvariController(baza, prvi.Id);

        await controller.ZacasnoRezerviraj(termin.Id, Sedezi((1, 1), (1, 2)));
        var rezultat = await controller.ZacasnoRezerviraj(termin.Id, Sedezi((1, 2), (3, 4)));

        Assert.AreEqual(200, Status(rezultat));

        var sedezi = (await baza.ZacasneRezervacije.ToListAsync())
            .Select(r => (r.Vrsta, r.Sedez))
            .OrderBy(s => s)
            .ToList();

        CollectionAssert.AreEqual(
            new[] { (1, 2), (3, 4) },
            sedezi);
    }

    [TestMethod]
    [DataRow("ProdanSedez", 409)]
    [DataRow("NeobstojecSedez", 400)]
    [DataRow("PodvojenSedez", 400)]
    [DataRow("BrezSedezev", 400)]
    [DataRow("PretekliTermin", 400)]
    [DataRow("NeobstojecTermin", 404)]
    [DataRow("NeprijavljenUporabnik", 401)]
    public async Task Test_Rezervacija_Napake(string primer, int status)
    {
        using var baza = UstvariBazo();
        var (termin, prvi, _) = await Pripravi(baza, primer == "PretekliTermin");

        int terminId = primer == "NeobstojecTermin" ? 99999 : termin.Id;
        int? uporabnikId = primer == "NeprijavljenUporabnik" ? null : prvi.Id;

        var vnos = primer switch
        {
            "ProdanSedez" => Sedezi((1, 1), (2, 5)),
            "NeobstojecSedez" => Sedezi((1, 11)),
            "PodvojenSedez" => Sedezi((1, 1), (1, 1)),
            "BrezSedezev" => Sedezi(),
            _ => Sedezi((1, 1))
        };

        var rezultat = await UstvariController(baza, uporabnikId)
            .ZacasnoRezerviraj(terminId, vnos);

        Assert.AreEqual(status, Status(rezultat));
        Assert.AreEqual(0, await baza.ZacasneRezervacije.CountAsync());
    }

    [TestMethod]
    public async Task Test_Rezervacija_PrikazInSprostitev()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, _) = await Pripravi(baza);

        var controller = UstvariController(baza, prvi.Id);

        Assert.AreEqual(404, Status(await controller.VrniRezervacijo(termin.Id)));

        await controller.ZacasnoRezerviraj(termin.Id, Sedezi((1, 1), (1, 2)));

        var prikaz = await controller.VrniRezervacijo(termin.Id);
        var ok = Assert.IsInstanceOfType<OkObjectResult>(prikaz);

        Assert.AreEqual(2, Lastnost(ok.Value!, "SteviloSedezev"));

        int preostalo = (int)Lastnost(ok.Value!, "PreostaloSekund")!;
        Assert.IsTrue(preostalo > 0 && preostalo <= ZacasnaRezervacija.TrajanjeMinut * 60);

        Assert.AreEqual(204, Status(await controller.SprostiRezervacijo(termin.Id)));
        Assert.AreEqual(0, await baza.ZacasneRezervacije.CountAsync());
        Assert.AreEqual(404, Status(await controller.SprostiRezervacijo(termin.Id)));
    }

    [TestMethod]
    public async Task Test_Rezervacija_VidnaVPrikazuDvoraneInIzbiri()
    {
        using var baza = UstvariBazo();
        var (termin, prvi, drugi) = await Pripravi(baza);

        await UstvariController(baza, prvi.Id)
            .ZacasnoRezerviraj(termin.Id, Sedezi((1, 1)));

        // Drug uporabnik vidi sedez kot rezerviran.
        var nacrtDrugi = await UstvariController(baza, drugi.Id).PrikaziDvorano(termin.Id);
        Assert.IsTrue(JeRezerviran(nacrtDrugi, 1, 1));
        Assert.IsFalse(JeRezerviran(nacrtDrugi, 1, 2));

        // Lastnik rezervacije svojega sedeza ne vidi kot zasedenega.
        var nacrtPrvi = await UstvariController(baza, prvi.Id).PrikaziDvorano(termin.Id);
        Assert.IsFalse(JeRezerviran(nacrtPrvi, 1, 1));

        // Izbira rezerviranega sedeza vrne konflikt.
        var izbira = await UstvariController(baza, drugi.Id)
            .IzberiSedeze(termin.Id, Sedezi((1, 1)));
        Assert.AreEqual(409, Status(izbira));
    }

    private static bool JeRezerviran(IActionResult rezultat, int vrsta, int sedez)
    {
        var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);
        var vrste = (IEnumerable<object>)Lastnost(ok.Value!, "Vrste")!;

        var izbranaVrsta = vrste.Single(v => (int)Lastnost(v, "Vrsta")! == vrsta);
        var sedezi = (IEnumerable<object>)Lastnost(izbranaVrsta, "Sedezi")!;
        var izbranSedez = sedezi.Single(s => (int)Lastnost(s, "Stevilka")! == sedez);

        return (bool)Lastnost(izbranSedez, "Rezerviran")!;
    }
}
