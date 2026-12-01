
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
    }
}
