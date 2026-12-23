using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/uporabnik")]
    [Authorize(Roles = "Administrator")]
    public class UporabnikController : ControllerBase
    {
        private readonly BazaContext baza;

        public UporabnikController(BazaContext baza)
        {
            this.baza = baza;
        }

        [HttpGet]
        public async Task<IActionResult> VrniUporabnike()
        {
            var uporabniki = await baza.Uporabniki
                .Select(u => new
                {
                    u.Id,
                    u.Ime,
                    u.Priimek,
                    u.Email,
                    u.Vloga,
                    u.Aktiven
                })
                .ToListAsync();

            return Ok(uporabniki);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> VrniUporabnika(int id)
        {
            var uporabnik = await baza.Uporabniki
                .Where(u => u.Id == id)
                .Select(u => new
                {
                    u.Id,
                    u.Ime,
                    u.Priimek,
                    u.Email,
                    u.Vloga,
                    u.Aktiven
                })
                .FirstOrDefaultAsync();

            if (uporabnik == null)
            {
                return NotFound(new
                {
                    sporocilo = "Uporabnik ne obstaja."
                });
            }

            return Ok(uporabnik);
        }

        [HttpPut("{id}/deaktiviraj")]
        public async Task<IActionResult> DeaktivirajUporabnika(
            int id, [FromQuery] bool potrditev = false)
        {
            var uporabnik = await baza.Uporabniki.FindAsync(id);

            if (uporabnik == null)
            {
                return NotFound(new
                {
                    sporocilo = "Uporabnik ne obstaja."
                });
            }

            if (!potrditev)
            {
                return BadRequest(new
                {
                    sporocilo = "Potrdite deaktivacijo uporabnika."
                });
            }

            uporabnik.Aktiven = false;

            await baza.SaveChangesAsync();

            return Ok(new
            {
                sporocilo = "Uporabnik je uspesno deaktiviran."
            });
        }
    }
}