using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/kosarica")]
    public class KosaricaController : ControllerBase
    {
        private readonly BazaContext baza;

        public KosaricaController(BazaContext _baza)
        {
            baza = _baza;
        }

        [HttpGet]
        public async Task<IActionResult> VrniKosarico()
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            DateTime zdaj = DateTime.Now;

            var rezervacije = await (
                from rezervacija in baza.ZacasneRezervacije
                join termin in baza.Termini
                    on rezervacija.TerminId equals termin.Id
                join predstava in baza.Predstave
                    on termin.PredstavaId equals predstava.Id
                where rezervacija.UporabnikId == uporabnikId
                    && rezervacija.PotekaOb > zdaj
                    && termin.Zacetek > zdaj
                    && !termin.Odpovedan
                    && predstava.Aktivna
                orderby termin.Zacetek, rezervacija.Vrsta, rezervacija.Sedez
                select new
                {
                    rezervacija.Id,
                    rezervacija.TerminId,
                    termin.PredstavaId,
                    predstava.Ime,
                    termin.Zacetek,
                    termin.Dvorana,
                    rezervacija.Vrsta,
                    rezervacija.Sedez,
                    rezervacija.VrstaKarte,
                    rezervacija.PotekaOb,
                    predstava.Cena
                }).ToListAsync();

            var vrsteDvoran = await baza.VrsteDvoran.ToListAsync();

            var karte = new List<object>();
            decimal skupaj = 0;

            foreach (var rezervacija in rezervacije)
            {
                var vrstaDvorane = vrsteDvoran.FirstOrDefault(v =>
                    string.Equals(v.Dvorana, rezervacija.Dvorana.Trim(),
                        StringComparison.OrdinalIgnoreCase)
                    && v.StevilkaVrste == rezervacija.Vrsta);

                var podatki = Cenik.PopustZaKarto(rezervacija.VrstaKarte);

                if (vrstaDvorane == null || podatki == null
                    || rezervacija.Cena == null)
                {
                    return Conflict("Cene karte ni mogoce izracunati.");
                }

                decimal cenaSedeza = Cenik.CenaSedeza(
                    rezervacija.Cena, vrstaDvorane.Kategorija)!.Value;

                var (popust, pogoj) = podatki.Value;

                decimal cena = Math.Round(
                    cenaSedeza * (100 - popust) / 100,
                    2, MidpointRounding.AwayFromZero);

                skupaj += cena;

                karte.Add(new
                {
                    rezervacija.Id,
                    rezervacija.TerminId,
                    rezervacija.PredstavaId,
                    rezervacija.Ime,
                    rezervacija.Zacetek,
                    rezervacija.Dvorana,
                    rezervacija.Vrsta,
                    rezervacija.Sedez,
                    rezervacija.VrstaKarte,
                    Kategorija = vrstaDvorane.Kategorija,
                    Cena = cena,
                    Popust = popust,
                    Pogoj = pogoj,
                    rezervacija.PotekaOb
                });
            }

            return Ok(new
            {
                Karte = karte,
                SteviloKart = karte.Count,
                Skupaj = skupaj,
                PlaciloMogoce = karte.Count > 0,
                Sporocilo = karte.Count == 0
                    ? "Kosarica je prazna."
                    : "Kosarica je pripravljena."
            });
        }

        [HttpPut("{terminId:int}")]
        public async Task<IActionResult> NastaviVrsteKart(
            int terminId, VrsteKartZahteva vnos)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            if (vnos.Sedezi == null || vnos.Sedezi.Count == 0
                || vnos.Sedezi.Any(s => s == null))
            {
                return BadRequest("Izberi vsaj eno karto.");
            }

            var vrsteKart = new Dictionary<(int, int), string>();

            foreach (var sedez in vnos.Sedezi)
            {
                string vrstaKarte = string.IsNullOrWhiteSpace(sedez.VrstaKarte)
                    ? "redna"
                    : sedez.VrstaKarte.Trim().ToLowerInvariant();

                if (Cenik.PopustZaKarto(vrstaKarte) == null)
                {
                    return BadRequest("Neveljavna vrsta karte.");
                }

                if (!vrsteKart.TryAdd((sedez.Vrsta, sedez.Sedez), vrstaKarte))
                {
                    return BadRequest("Isti sedez je izbran veckrat.");
                }
            }

            var termin = await baza.Termini.FindAsync(terminId);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            DateTime zdaj = DateTime.Now;
            if (termin.Odpovedan)
            {
                return Conflict("Termin je odpovedan.");
            }
            if (termin.Zacetek <= zdaj)
            {
                return Conflict("Termin je ze potekel.");
            }

            var rezervacije = await baza.ZacasneRezervacije
                .Where(r => r.UporabnikId == uporabnikId
                    && r.TerminId == terminId
                    && r.PotekaOb > zdaj)
                .ToListAsync();

            if (vrsteKart.Keys.Any(k => !rezervacije.Any(r =>
                r.Vrsta == k.Item1 && r.Sedez == k.Item2)))
            {
                return Conflict("Za izbrane sedeze nimas aktivne rezervacije.");
            }

            foreach (var rezervacija in rezervacije)
            {
                if (vrsteKart.TryGetValue(
                    (rezervacija.Vrsta, rezervacija.Sedez), out var vrstaKarte))
                {
                    rezervacija.VrstaKarte = vrstaKarte;
                }
            }

            await baza.SaveChangesAsync();

            return await VrniKosarico();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> OdstraniKarto(int id)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            var rezervacija = await baza.ZacasneRezervacije
                .FirstOrDefaultAsync(r =>
                    r.Id == id && r.UporabnikId == uporabnikId);

            if (rezervacija == null)
            {
                return NotFound("Karta ne obstaja v kosarici.");
            }

            baza.ZacasneRezervacije.Remove(rezervacija);

            await baza.SaveChangesAsync();

            return await VrniKosarico();
        }

        private int? TrenutniUporabnikId()
        {
            string? vrednost = User.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(vrednost, out int uporabnikId)
                ? uporabnikId
                : null;
        }
    }
}