using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Controllers;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class EKartaTests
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

    // Ana kupi dve karti za Hamleta (vrsta 3, sedeza 4 in 5).
    private static async Task<(List<KupljenaKarta> Karte, Uporabnik Ana, Uporabnik Bor)> Pripravi(
        BazaContext baza)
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

        var rezervacija = await NastaviUporabnika(new TerminController(baza), ana.Id)
            .ZacasnoRezerviraj(termin.Id, new IzbiraSedezevZahteva
            {
                Sedezi =
                {
                    new SedezZahteva { Vrsta = 3, Sedez = 4 },
                    new SedezZahteva { Vrsta = 3, Sedez = 5 }
                }
            });
        Assert.IsInstanceOfType<OkObjectResult>(rezervacija);

        var placilo = await NastaviUporabnika(new PlaciloController(baza), ana.Id)
            .IzvediPlacilo(new PlaciloZahteva
            {
                ImetnikKartice = "Ana Test",
                StevilkaKartice = "4111111111111111",
                DatumVeljavnosti = DateTime.Now.AddYears(2).ToString("MM'/'yyyy"),
                Cvv = "123"
            });
        Assert.IsInstanceOfType<OkObjectResult>(placilo);

        var karte = await baza.KupljeneKarte
            .OrderBy(k => k.Sedez)
            .ToListAsync();

        return (karte, ana, bor);
    }

    private static int Status(IActionResult rezultat)
    {
        return rezultat switch
        {
            FileContentResult => 200,
            ObjectResult o => o.StatusCode ?? 200,
            StatusCodeResult s => s.StatusCode,
            ForbidResult => 403,
            _ => throw new AssertFailedException("Nepricakovan rezultat.")
        };
    }

    // "Skeniranje": QR matriko izrisemo kot sliko in jo preberemo z ZXing.
    private static string Skeniraj(bool[,] matrika)
    {
        const int povecava = 4;
        int moduli = matrika.GetLength(0);
        int velikost = moduli * povecava;
        var slika = new byte[velikost * velikost];

        for (int y = 0; y < velikost; y++)
        {
            for (int x = 0; x < velikost; x++)
            {
                slika[y * velikost + x] = matrika[y / povecava, x / povecava] ? (byte)0 : (byte)255;
            }
        }

        var vir = new RGBLuminanceSource(slika, velikost, velikost,
            RGBLuminanceSource.BitmapFormat.Gray8);

        var rezultat = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(vir)));

        Assert.IsNotNull(rezultat, "QR kode ni mogoce prebrati.");

        return rezultat.Text;
    }

    [TestMethod]
    public async Task Test_EKarta_PdfVsebujePodatkeInQrKodo()
    {
        using var baza = UstvariBazo();
        var (karte, ana, _) = await Pripravi(baza);
        var karta = karte[0];

        var rezultat = await NastaviUporabnika(new KarteController(baza), ana.Id)
            .PrenesiPdf(karta.Id);

        var datoteka = Assert.IsInstanceOfType<FileContentResult>(rezultat);
        Assert.AreEqual("application/pdf", datoteka.ContentType);
        Assert.AreEqual($"e-karta-{karta.Id}.pdf", datoteka.FileDownloadName);

        string pdf = Encoding.Latin1.GetString(datoteka.FileContents);

        Assert.IsTrue(pdf.StartsWith("%PDF-1.4"));
        Assert.IsTrue(pdf.TrimEnd().EndsWith("%%EOF"));

        // Predstava, termin, vrsta in sedez
        StringAssert.Contains(pdf, "(Hamlet) Tj");
        StringAssert.Contains(pdf, "(" + karta.Zacetek.ToString("d. M. yyyy") + ") Tj");
        StringAssert.Contains(pdf, "(19:30) Tj");
        StringAssert.Contains(pdf, "(Vrsta:) Tj");
        StringAssert.Contains(pdf, "(3) Tj");
        StringAssert.Contains(pdf, "(Sedež:) Tj".Replace('ž', (char)0x9E));
        StringAssert.Contains(pdf, "(4) Tj");
        StringAssert.Contains(pdf, "(" + karta.Koda + ") Tj");

        // QR koda: v PDF je izrisan vsak temen modul matrike
        var matrika = EKarta.QrMatrika(karta.Koda);
        int temni = matrika.Cast<bool>().Count(m => m);

        Assert.IsTrue(temni > 0);
        Assert.AreEqual(temni, Regex.Matches(pdf, @" re\r?\n").Count);
    }

    [TestMethod]
    public async Task Test_EKarta_VsakaKartaImaSvojoQrKodo()
    {
        using var baza = UstvariBazo();
        var (karte, _, _) = await Pripravi(baza);

        Assert.AreEqual(2, karte.Count);
        Assert.AreNotEqual(karte[0].Koda, karte[1].Koda);
        Assert.IsTrue(karte.All(k => Regex.IsMatch(k.Koda, "^[0-9A-F]{32}$")));

        string prva = Skeniraj(EKarta.QrMatrika(karte[0].Koda));
        string druga = Skeniraj(EKarta.QrMatrika(karte[1].Koda));

        Assert.AreNotEqual(prva, druga);
    }

    [TestMethod]
    public async Task Test_EKarta_SkeniranaKodaUstrezaKartiVBazi()
    {
        using var baza = UstvariBazo();
        var (karte, ana, _) = await Pripravi(baza);
        var controller = NastaviUporabnika(new KarteController(baza), ana.Id);

        foreach (var karta in karte)
        {
            string prebrano = Skeniraj(EKarta.QrMatrika(karta.Koda));

            Assert.AreEqual(karta.Koda, prebrano);

            var rezultat = await controller.KartaPoKodi(prebrano.ToLowerInvariant());
            var ok = Assert.IsInstanceOfType<OkObjectResult>(rezultat);

            Assert.AreEqual(karta.Id, ok.Value!.GetType().GetProperty("Id")!.GetValue(ok.Value));
        }

        Assert.AreEqual(404, Status(await controller.KartaPoKodi("NEOBSTOJECAKODA")));
    }

    [TestMethod]
    public async Task Test_EKarta_QrSlika()
    {
        using var baza = UstvariBazo();
        var (karte, ana, _) = await Pripravi(baza);

        var rezultat = await NastaviUporabnika(new KarteController(baza), ana.Id)
            .PrenesiQr(karte[0].Id);

        var datoteka = Assert.IsInstanceOfType<FileContentResult>(rezultat);

        Assert.AreEqual("image/png", datoteka.ContentType);
        CollectionAssert.AreEqual(
            new byte[] { 0x89, 0x50, 0x4E, 0x47 },
            datoteka.FileContents.Take(4).ToArray());
    }

    [TestMethod]
    public async Task Test_EKarta_Dostop()
    {
        using var baza = UstvariBazo();
        var (karte, _, bor) = await Pripravi(baza);
        var karta = karte[0];

        var tuj = NastaviUporabnika(new KarteController(baza), bor.Id);

        Assert.AreEqual(403, Status(await tuj.PrenesiPdf(karta.Id)));
        Assert.AreEqual(403, Status(await tuj.PrenesiQr(karta.Id)));
        Assert.AreEqual(403, Status(await tuj.KartaPoKodi(karta.Koda)));
        Assert.AreEqual(404, Status(await tuj.PrenesiPdf(99999)));

        var neprijavljen = NastaviUporabnika(new KarteController(baza), null);

        Assert.AreEqual(401, Status(await neprijavljen.PrenesiPdf(karta.Id)));
    }
}
