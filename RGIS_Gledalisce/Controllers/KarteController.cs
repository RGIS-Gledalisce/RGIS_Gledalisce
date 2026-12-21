using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;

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
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            var podatki = await (
                from karta in baza.KupljeneKarte
                join nakup in baza.Nakupi
                    on karta.NakupId equals nakup.Id
                where karta.Id == id
                select new { Karta = karta, nakup.UporabnikId, nakup.DatumNakupa })
                .FirstOrDefaultAsync();

            if (podatki == null)
            {
                return NotFound("Karta ne obstaja.");
            }

            if (podatki.UporabnikId != uporabnikId)
            {
                return Forbid();
            }

            return Ok(Prikaz(podatki.Karta, podatki.DatumNakupa));
        }

        private static object Prikaz(KupljenaKarta karta, DateTime datumNakupa)
        {
            return new
            {
                karta.Id,
                karta.NakupId,
                karta.TerminId,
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
