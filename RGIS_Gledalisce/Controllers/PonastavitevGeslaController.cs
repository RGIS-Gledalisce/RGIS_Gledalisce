using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/registracija")]
    public class PonastavitevGeslaController(BazaContext baza, TestniPredal predal,
        IWebHostEnvironment okolje, IConfiguration nastavitve) : ControllerBase
    {
        [HttpPost("pozabljeno-geslo")]
        public async Task<IActionResult> PozabljenoGeslo(PozabljenoGesloZahteva zahteva)
        {
            if (!okolje.IsDevelopment() || string.IsNullOrWhiteSpace(nastavitve["TestniPredalKljuc"]))
            {
                return StatusCode(503, new { sporocilo = "Pošiljanje kode ni nastavljeno." });
            }

            string email = zahteva.Email.Trim().ToLowerInvariant();
            var uporabnik = await baza.Uporabniki.SingleOrDefaultAsync(u => u.Email == email && u.Aktiven);
            if (uporabnik != null)
            {
                predal.Poslji(uporabnik);
            }

            return Ok(new { sporocilo = "Če račun obstaja, je bila poslana koda za ponastavitev gesla." });
        }

        [HttpPost("ponastavi-geslo")]
        public async Task<IActionResult> PonastaviGeslo(PonastaviGesloZahteva zahteva)
        {
            string email = zahteva.Email.Trim().ToLowerInvariant();
            var uporabnik = await baza.Uporabniki.SingleOrDefaultAsync(u => u.Email == email && u.Aktiven);
            if (uporabnik == null || !predal.Porabi(uporabnik, zahteva.Koda))
            {
                return BadRequest(new { sporocilo = "Koda ni veljavna ali je potekla." });
            }

            var hasher = new PasswordHasher<Uporabnik>();
            uporabnik.GesloHash = hasher.HashPassword(uporabnik, zahteva.NovoGeslo);
            await baza.SaveChangesAsync();
            return Ok(new { sporocilo = "Geslo je uspešno ponastavljeno." });
        }
    }
}
