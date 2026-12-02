
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/termin")]
    public class TerminController : ControllerBase
    {
        private readonly BazaContext baza;

        public TerminController(BazaContext _baza)
        {
            this.baza = _baza;
        }

        [HttpGet("")]
        public async Task<IActionResult> VrniTermine()
        {
            var termini = await (
                from termin in baza.Termini
                join predstava in baza.Predstave
                    on termin.PredstavaId equals predstava.Id
                orderby termin.Zacetek
                select new
                {
                    termin.Id,
                    termin.PredstavaId,
                    predstava.Ime,
                    termin.Zacetek,
                    termin.Dvorana
                }).ToListAsync();

            return Ok(termini);
        }
        [HttpGet("predstava/{predstavaId:int}")]
        public async Task<IActionResult> VrniTerminePredstave(int predstavaId)
        {
            var predstava = await baza.Predstave.FindAsync(predstavaId);

            if (predstava == null)
            {
                return NotFound("Predstava ne obstaja.");
            }

            DateTime zdaj = DateTime.Now;
            string imePredstave = predstava.Ime;

            var termini = await (
                from termin in baza.Termini
                where termin.PredstavaId == predstavaId
                    && termin.Zacetek > zdaj
                orderby termin.Zacetek
                select new
                {
                    termin.Id,
                    termin.PredstavaId,
                    Ime = imePredstave,
                    termin.Zacetek,
                    termin.Dvorana,
                    ProstaMesta = termin.Kapaciteta - termin.ProdaneKarte,
                    Razprodan = termin.ProdaneKarte >= termin.Kapaciteta
                }).ToListAsync();

            return Ok(termini);
        }

        [HttpGet("{id:int}/izbira")]
        public async Task<IActionResult> IzberiTermin(int id)
        {
            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (termin.Zacetek <= DateTime.Now)
            {
                return BadRequest("Termin je ze potekel in ga ni mogoce izbrati.");
            }

            if (termin.ProdaneKarte >= termin.Kapaciteta)
            {
                return Conflict("Termin je razprodan.");
            }

            var predstava = await baza.Predstave.FindAsync(termin.PredstavaId);

            return Ok(new
            {
                termin.Id,
                termin.PredstavaId,
                Ime = predstava?.Ime,
                termin.Zacetek,
                termin.Dvorana,
                ProstaMesta = termin.Kapaciteta - termin.ProdaneKarte,
                Sporocilo = "Termin izbran. Nadaljuj z izbiro sedezev."
            });
        }
        [Authorize(Roles = "Administrator")]
        [HttpPost("")]
        public async Task<IActionResult> DodajTermin(TerminZahteva vnos)
        {
            var predstava = await baza.Predstave.FindAsync(vnos.PredstavaId);

            if (predstava == null)
            {
                return NotFound("Predstava ne obstaja.");
            }

            string[] formati =
            {
                "yyyy-MM-ddTHH:mm",
                "yyyy-MM-ddTHH:mm:ss"
            };

            if (!DateTime.TryParseExact(vnos.Zacetek, formati,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime zacetek))
            {
                return BadRequest("Datum in ura termina sta obvezna.");
            }

            if (string.IsNullOrWhiteSpace(vnos.Dvorana))
            {
                return BadRequest("Dvorana je obvezna.");
            }

            string dvorana = vnos.Dvorana.Trim();

            DateTime konec = zacetek.AddMinutes(predstava.Dolzina);

            var termini = await (
                from termin in baza.Termini
                join p in baza.Predstave
                    on termin.PredstavaId equals p.Id
                select new
                {
                    termin.Zacetek,
                    termin.Dvorana,
                    p.Dolzina
                }).ToListAsync();

            foreach (var termin in termini)
            {
                DateTime konecTermina =
                    termin.Zacetek.AddMinutes(termin.Dolzina);

                if (string.Equals(termin.Dvorana, dvorana,
                    StringComparison.OrdinalIgnoreCase)
                    && zacetek < konecTermina
                    && konec > termin.Zacetek)
                {
                    return Conflict("Dvorana je v tem terminu ze zasedena.");
                }
            }

            Termin novTermin = new Termin();
            novTermin.PredstavaId = vnos.PredstavaId;
            novTermin.Zacetek = zacetek;
            novTermin.Dvorana = dvorana;

            baza.Termini.Add(novTermin);
            await baza.SaveChangesAsync();

            return Ok(novTermin);
        }
        [HttpGet("{id:int}/dvorana")]
        public async Task<IActionResult> PrikaziDvorano(int id)
        {
            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            string dvorana = termin.Dvorana.Trim().ToLower();

            var vrste = await baza.VrsteDvoran
                .Where(v => v.Dvorana.ToLower() == dvorana)
                .OrderBy(v => v.StevilkaVrste)
                .ToListAsync();

            if (vrste.Count == 0)
            {
                return NotFound("Postavitev dvorane ne obstaja.");
            }

            var zasedeni = (await baza.ZasedeniSedezi
                .Where(z => z.TerminId == id)
                .ToListAsync())
                .Select(z => (z.Vrsta, z.Sedez))
                .ToHashSet();

            var nacrt = vrste.Select(v => new
            {
                Vrsta = v.StevilkaVrste,
                Sedezi = Enumerable.Range(1, v.SteviloSedezev)
                    .Select(s => new
                    {
                        Stevilka = s,
                        Zaseden = zasedeni.Contains((v.StevilkaVrste, s))
                    })
            });

            return Ok(new
            {
                TerminId = termin.Id,
                termin.Dvorana,
                Vrste = nacrt
            });
        }
        [HttpPost("{id:int}/sedezi")]
        public async Task<IActionResult> IzberiSedeze(int id, IzbiraSedezevZahteva vnos)
        {
            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (termin.Zacetek <= DateTime.Now)
            {
                return BadRequest("Termin je ze potekel.");
            }

            if (vnos.Sedezi == null || vnos.Sedezi.Count == 0)
            {
                return BadRequest("Izberi vsaj en sedez.");
            }

            var izbrani = vnos.Sedezi
                .Select(s => (s.Vrsta, s.Sedez))
                .ToList();

            if (izbrani.Distinct().Count() != izbrani.Count)
            {
                return BadRequest("Isti sedez je izbran veckrat.");
            }

            string dvorana = termin.Dvorana.Trim().ToLower();

            var vrste = await baza.VrsteDvoran
                .Where(v => v.Dvorana.ToLower() == dvorana)
                .ToDictionaryAsync(v => v.StevilkaVrste, v => v.SteviloSedezev);

            foreach (var (vrsta, sedez) in izbrani)
            {
                if (!vrste.TryGetValue(vrsta, out int steviloSedezev)
                    || sedez < 1 || sedez > steviloSedezev)
                {
                    return BadRequest($"Sedez {sedez} v vrsti {vrsta} ne obstaja.");
                }
            }

            var zasedeni = (await baza.ZasedeniSedezi
                .Where(z => z.TerminId == id)
                .ToListAsync())
                .Select(z => (z.Vrsta, z.Sedez))
                .ToHashSet();

            var zasedeniIzbrani = izbrani
                .Where(s => zasedeni.Contains(s))
                .ToList();

            if (zasedeniIzbrani.Count > 0)
            {
                return Conflict(new
                {
                    Sporocilo = "Nekateri izbrani sedezi so ze zasedeni.",
                    Sedezi = zasedeniIzbrani.Select(s => new { s.Vrsta, s.Sedez })
                });
            }

            return Ok(new
            {
                TerminId = termin.Id,
                termin.Dvorana,
                termin.Zacetek,
                SteviloSedezev = izbrani.Count,
                Sedezi = izbrani
                    .OrderBy(s => s.Vrsta)
                    .ThenBy(s => s.Sedez)
                    .Select(s => new { s.Vrsta, s.Sedez })
            });
        }

    }
}
