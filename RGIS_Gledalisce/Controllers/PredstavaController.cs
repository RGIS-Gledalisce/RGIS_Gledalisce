using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using RGIS_Gledalisce.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Zahteve;
using RGIS_Gledalisce.Models;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/predstava")]
    public class PredstavaController : ControllerBase
    {
        private readonly BazaContext baza;

        public PredstavaController(BazaContext _baza)
        {
            this.baza = _baza;
        }

        [HttpGet("")]
        public async Task<IActionResult> VrniPredstave()
        {
            var predstave = await baza.Predstave.ToListAsync();

            return Ok(predstave);
        }

        [HttpGet("iskanje")]
        public async Task<IActionResult> IsciPredstave([FromQuery] string? naslov = null)
        {
            var predstave = await baza.Predstave.ToListAsync();

            if (string.IsNullOrWhiteSpace(naslov))
            {
                return Ok(predstave);
            }

            var najdene = predstave
                .Where(p => p.Ime.Contains(naslov.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (najdene.Count == 0)
            {
                return Ok(new { Sporocilo = "Ni najdenih predstav." });
            }

            return Ok(najdene);
        }
        [Authorize(Roles = "Administrator")]
        [HttpPost("")]
        public async Task<IActionResult> DodajPredstavo(PredstavaZahteva vnos)
        {
            Predstava novaPredstava = new Predstava();
            novaPredstava.Ime = vnos.Ime;
            novaPredstava.Opis = vnos.Opis;
            novaPredstava.Zanr = vnos.Zanr;
            novaPredstava.Reziser = vnos.Reziser;
            novaPredstava.Dolzina = vnos.Dolzina;
            novaPredstava.Cena = vnos.Cena;

            if (vnos.Zacetek != null)
            {
                novaPredstava.Zacetek = vnos.Zacetek.Value;
            }
            else
            {
                novaPredstava.Zacetek = DateTime.Now;
            }

            baza.Predstave.Add(novaPredstava);
            await baza.SaveChangesAsync();

            return Ok(novaPredstava);
        }

        [Authorize(Roles = "Administrator")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> OdstraniPredstavo([FromRoute] int id)
        {
            var predstava = await baza.Predstave.FindAsync(id);

            if (predstava == null)
            {
                return NotFound("Predstava ne obstaja.");
            }

            baza.Predstave.Remove(predstava);
            await baza.SaveChangesAsync();

            return Ok("Predstava uspešno odstranjena.");
        }

        [Authorize(Roles = "Administrator")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UrediPredstavo([FromRoute] int id, [FromBody] PredstavaZahteva vnos)
        {
            var predstava = await baza.Predstave.FindAsync(id);

            if (predstava == null)
            {
                return NotFound("Predstava ne obstaja.");
            }

            predstava.Ime = vnos.Ime;
            predstava.Opis = vnos.Opis;
            predstava.Zanr = vnos.Zanr;
            predstava.Reziser = vnos.Reziser;
            predstava.Dolzina = vnos.Dolzina;
            predstava.Cena = vnos.Cena ?? predstava.Cena;

            if (vnos.Zacetek != null)
            {
                predstava.Zacetek = vnos.Zacetek.Value;
            }

            await baza.SaveChangesAsync();

            return Ok(predstava);
        }

        [HttpGet("isci-zanr/{zanr?}")]
        public async Task<ActionResult> IsciPoZanru([FromRoute] string? zanr)
        {
            var predstave = await baza.Predstave.ToListAsync();

            if (zanr == null || zanr == "")
            {
                return Ok(predstave.ToList());
            }

            var najdene = predstave
                .Where(p => p.Zanr.Equals(zanr.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            return Ok(najdene);
        }

        [HttpGet("predstave-tedna")]
        public async Task<ActionResult> PredstaveTedna()
        {
            // Dobis predstave
            var predstave = await baza.Predstave.ToListAsync();

            // Dobis termine samo iz trenutnega tedna
            var today = DateTime.Today;
            var monday = today.AddDays(-((int)today.DayOfWeek + 6) % 7);

            var termini = await baza.Termini
                .Where(t => t.Zacetek >= monday && t.Zacetek < monday.AddDays(7))
                .ToListAsync();

            List<PredstaveTednaZahteva> predstaveTedna = new List<PredstaveTednaZahteva>();

            foreach (var p in predstave)
            {
                int ogledi = 0;
                foreach (var t in termini)
                {
                    if (t.PredstavaId == p.Id)
                    {
                        ogledi += t.ProdaneKarte;
                    }
                }
                PredstaveTednaZahteva nova = new PredstaveTednaZahteva { Predstava = p, Ogledi = ogledi };
                predstaveTedna.Add(nova);
            }

            var sortiranePredstaveTedna = predstaveTedna.OrderByDescending(p => p.Ogledi).ToList();

            return Ok(sortiranePredstaveTedna);
        }

        [HttpGet("podrobnosti-predstave/{id}")]
        public async Task<ActionResult> PodrobnostiPredstave([FromRoute] int id)
        {
            var predstave = await baza.Predstave.ToListAsync();

            foreach (var p in predstave) 
            {
                if (p.Id == id)
                {
                    return Ok(p);
                }
            }

            return NotFound("Ta predstava ne obstaja.");
        }

    }
}
