using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/prijava")]
    public class PrijavaController : ControllerBase
    {
        private readonly BazaContext _baza;

        public PrijavaController(BazaContext baza)
        {
            _baza = baza;
        }

        [HttpPost]
        public async Task<IActionResult> Prijava([FromBody] PrijavaZahteva zahteva)
        {
            if (string.IsNullOrWhiteSpace(zahteva.Email) ||
                string.IsNullOrWhiteSpace(zahteva.Geslo))
            {
                return BadRequest(new { sporocilo = "E-pošta in geslo sta obvezna." });
            }

            string email = zahteva.Email.Trim().ToLowerInvariant();

            var uporabnik = await _baza.Uporabniki
                .FirstOrDefaultAsync(u => u.Email == email);

            if (uporabnik == null)
            {
                return Unauthorized(new { sporocilo = "Napačna e-pošta ali geslo." });
            }

            var preverjanje = new PasswordHasher<Uporabnik>()
                .VerifyHashedPassword(uporabnik, uporabnik.GesloHash, zahteva.Geslo);

            if (preverjanje == PasswordVerificationResult.Failed)
            {
                return Unauthorized(new { sporocilo = "Napačna e-pošta ali geslo." });
            }

            if (!uporabnik.Aktiven)
            {
                return Unauthorized(new { sporocilo = "Uporabniski racun je deaktiviran." });
            }

            await NastaviPrijavniPiskotek(uporabnik);

            return Ok(new
            {
                sporocilo = "Prijava je uspešna.",
                uporabnik.Id,
                uporabnik.Ime,
                uporabnik.Priimek,
                uporabnik.Email,
                uporabnik.Vloga
            });
        }

        private async Task NastaviPrijavniPiskotek(Uporabnik uporabnik)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, uporabnik.Id.ToString()),
                new Claim("verzijaGesla", uporabnik.VerzijaGesla()),
                new Claim(ClaimTypes.Name, uporabnik.Ime),
                new Claim(ClaimTypes.Email, uporabnik.Email),
                new Claim(ClaimTypes.Role, uporabnik.Vloga)
            };

            var identiteta = new ClaimsIdentity(
                claims, CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identiteta);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal);
        }

        [Authorize]
        [HttpGet("profil")]
        public async Task<IActionResult> Profil([FromQuery(Name = "id")] int? zahtevaniId = null)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            {
                return Unauthorized();
            }

            if (zahtevaniId.HasValue && zahtevaniId.Value != id)
            {
                return Forbid();
            }

            var uporabnik = await _baza.Uporabniki.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == id);

            if (uporabnik == null)
            {
                return NotFound();
            }

            return Ok(new
            {
                sporocilo = "Dostop do zaščitenih podatkov je dovoljen.",
                id = uporabnik.Id.ToString(),
                ime = uporabnik.Ime,
                priimek = uporabnik.Priimek,
                email = uporabnik.Email,
                vloga = uporabnik.Vloga
            });
        }

        [Authorize]
        [HttpPut("profil")]
        public async Task<IActionResult> UrediProfil([FromBody] UrediProfilZahteva zahteva)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            {
                return Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(zahteva.Ime) ||
                string.IsNullOrWhiteSpace(zahteva.Priimek) ||
                string.IsNullOrWhiteSpace(zahteva.Email))
            {
                return BadRequest(new { sporocilo = "Vsa polja so obvezna." });
            }

            string email = zahteva.Email.Trim().ToLowerInvariant();
            if (!new EmailAddressAttribute().IsValid(email))
            {
                return BadRequest(new { sporocilo = "E-poštni naslov ni veljaven." });
            }

            var uporabnik = await _baza.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
            if (uporabnik == null)
            {
                return NotFound();
            }

            const string zasedenEmail = "E-poštni naslov je že zaseden.";
            if (await _baza.Uporabniki.AnyAsync(u => u.Email == email && u.Id != id))
            {
                return Conflict(new { sporocilo = zasedenEmail });
            }

            uporabnik.Ime = zahteva.Ime.Trim();
            uporabnik.Priimek = zahteva.Priimek.Trim();
            uporabnik.Email = email;

            try
            {
                await _baza.SaveChangesAsync();
            }
            // Med preverjanjem in shranjevanjem lahko naslov zasede drug uporabnik.
            catch (DbUpdateException napaka) when (
                napaka.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
            {
                return Conflict(new { sporocilo = zasedenEmail });
            }

            await NastaviPrijavniPiskotek(uporabnik);
            return Ok(new { sporocilo = "Profil je uspešno posodobljen." });
        }

        [Authorize]
        [HttpPut("spremeni-geslo")]
        public async Task<IActionResult> SpremeniGeslo([FromBody] SpremeniGesloZahteva zahteva)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            {
                return Unauthorized();
            }

            var uporabnik = await _baza.Uporabniki.FirstOrDefaultAsync(u => u.Id == id && u.Aktiven);
            if (uporabnik == null)
            {
                return Unauthorized();
            }

            var hasher = new PasswordHasher<Uporabnik>();
            var preverjanje = hasher.VerifyHashedPassword(uporabnik, uporabnik.GesloHash, zahteva.StaroGeslo);
            if (preverjanje == PasswordVerificationResult.Failed)
            {
                return BadRequest(new { sporocilo = "Trenutno geslo ni pravilno." });
            }

            if (zahteva.NovoGeslo == zahteva.StaroGeslo)
            {
                return BadRequest(new { sporocilo = "Novo geslo se mora razlikovati od trenutnega." });
            }

            uporabnik.GesloHash = hasher.HashPassword(uporabnik, zahteva.NovoGeslo);
            await _baza.SaveChangesAsync();

            await NastaviPrijavniPiskotek(uporabnik);
            return Ok(new { sporocilo = "Geslo je uspešno spremenjeno." });
        }

        [Authorize]
        [HttpDelete("profil")]
        public async Task<IActionResult> IzbrisiRacun([FromQuery] bool? potrditev = null)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            {
                return Unauthorized();
            }

            if (potrditev == null)
            {
                return BadRequest(new { sporocilo = "Potrdite izbris računa." });
            }

            if (potrditev == false)
            {
                return Ok(new { sporocilo = "Izbris računa je preklican." });
            }

            var uporabnik = await _baza.Uporabniki.FindAsync(id);
            if (uporabnik == null)
            {
                return NotFound();
            }

            _baza.Uporabniki.Remove(uporabnik);
            await _baza.SaveChangesAsync();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return Ok(new { sporocilo = "Račun je uspešno izbrisan." });
        }

        [Authorize]
        [HttpPost("odjava")]
        public async Task<IActionResult> Odjava()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return Ok(new
            {
                sporocilo = "Odjava je uspešna."
            });
        }
    }
}
