using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;

namespace RGIS_Gledalisce.Controllers
{
    // 16 Moje karte: pregled kupljenih kart za prihajajoce predstave
    [ApiController]
    [Authorize]
    [Route("api/karte")]
    public class KarteController : ControllerBase
    {
        private readonly BazaContext baza;

        public KarteController(BazaContext _baza)
        {
            baza = _baza;
        }

        [HttpGet("moje")]
        public async Task<IActionResult> MojeKarte(
            [FromQuery(Name = "uporabnikId")] int? zahtevaniId = null)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            // Karte drugega uporabnika niso dostopne
            if (zahtevaniId.HasValue && zahtevaniId.Value != uporabnikId)
            {
                return Forbid();
            }

            DateTime zdaj = DateTime.Now;

            var karte = await (
                from karta in baza.KupljeneKarte
                join nakup in baza.Nakupi
                    on karta.NakupId equals nakup.Id
                where nakup.UporabnikId == uporabnikId
                    && karta.Zacetek > zdaj
                orderby karta.Zacetek, karta.Vrsta, karta.Sedez
                select new { Karta = karta, nakup.DatumNakupa })
                .ToListAsync();

            return Ok(karte.Select(k => Prikaz(k.Karta, k.DatumNakupa)));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> VrniKarto(int id)
        {
            var (napaka, karta, nakup) = await LastnaKarta(k => k.Id == id);

            if (napaka != null)
            {
                return napaka;
            }

            return Ok(Prikaz(karta!, nakup!.DatumNakupa));
        }

        // 29 E-karta: prenos karte v obliki PDF z QR kodo
        [HttpGet("{id:int}/pdf")]
        public async Task<IActionResult> PrenesiPdf(int id)
        {
            var (napaka, karta, nakup) = await LastnaKarta(k => k.Id == id);

            if (napaka != null)
            {
                return napaka;
            }

            return File(EKarta.Pdf(karta!, nakup!), "application/pdf",
                $"e-karta-{karta!.Id}.pdf");
        }

        // 29 E-karta: samo QR koda karte kot slika PNG
        [HttpGet("{id:int}/qr")]
        public async Task<IActionResult> PrenesiQr(int id)
        {
            var (napaka, karta, _) = await LastnaKarta(k => k.Id == id);

            if (napaka != null)
            {
                return napaka;
            }

            return File(EKarta.QrPng(karta!.Koda), "image/png");
        }

        // 29 E-karta: koda, prebrana iz QR kode, vrne pripadajoco karto
        [HttpGet("koda/{koda}")]
        public async Task<IActionResult> KartaPoKodi(string koda)
        {
            string iskana = koda.Trim().ToUpperInvariant();

            var (napaka, karta, nakup) = await LastnaKarta(k => k.Koda == iskana);

            if (napaka != null)
            {
                return napaka;
            }

            return Ok(Prikaz(karta!, nakup!.DatumNakupa));
        }

        // Poisce karto in preveri, da pripada prijavljenemu uporabniku.
        private async Task<(IActionResult? Napaka, KupljenaKarta? Karta, Nakup? Nakup)>
            LastnaKarta(System.Linq.Expressions.Expression<Func<KupljenaKarta, bool>> pogoj)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return (Unauthorized(), null, null);
            }

            var karta = await baza.KupljeneKarte.FirstOrDefaultAsync(pogoj);

            if (karta == null)
            {
                return (NotFound("Karta ne obstaja."), null, null);
            }

            var nakup = await baza.Nakupi.FindAsync(karta.NakupId);

            if (nakup == null || nakup.UporabnikId != uporabnikId)
            {
                return (Forbid(), null, null);
            }

            return (null, karta, nakup);
        }

        private static object Prikaz(KupljenaKarta karta, DateTime datumNakupa)
        {
            return new
            {
                karta.Id,
                karta.NakupId,
                karta.TerminId,
                karta.Koda,
                Predstava = karta.ImePredstave,
                Datum = karta.Zacetek.ToString("yyyy-MM-dd"),
                Ura = karta.Zacetek.ToString("HH:mm"),
                karta.Zacetek,
                karta.Dvorana,
                karta.Vrsta,
                karta.Sedez,
                karta.VrstaKarte,
                karta.Cena,
                DatumNakupa = datumNakupa
            };
        }

        private int? TrenutniUporabnikId()
        {
            string? vrednost = User?.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(vrednost, out int uporabnikId) && uporabnikId > 0
                ? uporabnikId
                : null;
        }
    }
}
