using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/registracija")]
    public class RegistracijaController : ControllerBase
    {
        private const int SqliteConstraintUnique = 2067;
        private readonly BazaContext baza;

        public RegistracijaController(BazaContext _baza)
        {
            baza = _baza;
        }


        [HttpPost]
        public async Task<IActionResult> Registriraj(RegistracijaZahteva zahteva)
        {
            // 1. Preverimo, ali so izpolnjena vsa polja.
            if (string.IsNullOrWhiteSpace(zahteva.Ime) ||
                string.IsNullOrWhiteSpace(zahteva.Priimek) ||
                string.IsNullOrWhiteSpace(zahteva.Email) ||
                string.IsNullOrWhiteSpace(zahteva.Geslo))
            {
                return BadRequest("Vsa polja so obvezna.");
            }

            // 2. Preverimo pravilnost e-postnega naslova.
            string email = zahteva.Email.Trim().ToLowerInvariant();

            if (!new EmailAddressAttribute().IsValid(email))
            {
                return BadRequest("E-postni naslov ni veljaven.");
            }

            // 3. Preverimo, ali uporabnik ze obstaja.
            bool obstaja = await baza.Uporabniki
                .AnyAsync(u => u.Email == email);

            if (obstaja)
            {
                return Conflict("Uporabnik s tem e-postnim naslovom ze obstaja.");
            }

            // 4. Ustvarimo novega uporabnika.
            var uporabnik = new Uporabnik
            {
                Ime = zahteva.Ime.Trim(),
                Priimek = zahteva.Priimek.Trim(),
                Email = email
            };

            // 5. Geslo varno pretvorimo v hash.
            var hasher = new PasswordHasher<Uporabnik>();

            uporabnik.GesloHash = hasher.HashPassword(
                uporabnik, zahteva.Geslo);

            // 6. Uporabnika shranimo v SQLite.
            baza.Uporabniki.Add(uporabnik);
            try
            {
                await baza.SaveChangesAsync();
            }
            catch (DbUpdateException napaka) when (
                napaka.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteConstraintUnique } sqliteNapaka &&
                sqliteNapaka.Message.Contains("'UNIQUE constraint failed: Uporabniki.Email'", StringComparison.Ordinal))
            {
                return Conflict("Uporabnik s tem e-postnim naslovom ze obstaja.");
            }

            // 7. Vrnemo odgovor brez gesla ali hasha.
            return StatusCode(201, new
            {
                uporabnik.Id,
                uporabnik.Ime,
                uporabnik.Priimek,
                uporabnik.Email,
                Sporocilo = "Registracija uspesna."
            });
        }

        [Authorize]
        [HttpPost("ponastavi-geslo")]
        public async Task<IActionResult> PonastavitevGesla([FromBody] PonastaviGesloZahteva zahteva)
        {
            // 1. Preverimo za prazna polja
            if (string.IsNullOrWhiteSpace(zahteva.StaroGeslo) || string.IsNullOrWhiteSpace(zahteva.NovoGeslo))
            {
                return BadRequest("Staro in novo geslo sta obvezna.");
            }

            // 2. Dobimo uporabnika iz poškotkov
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
            {
                return Unauthorized();
            }

            // 3. Najdemo uporabnika va bazi
            var uporabnik = await baza.Uporabniki.FirstOrDefaultAsync(u => u.Id.ToString() == userId);

            if (uporabnik == null)
            {
                return NotFound("Uporabnik ni bil najden.");
            }
            
            var hasher = new PasswordHasher<Uporabnik>();

            // 4. Preverimo staro geslo
            var preverjanje = hasher.VerifyHashedPassword(uporabnik, uporabnik.GesloHash, zahteva.StaroGeslo);

            if (preverjanje == PasswordVerificationResult.Failed)
            {
                return BadRequest("Staro geslo ni pravilno.");
            }

            // 5. Šifriramo novo geslo
            uporabnik.GesloHash = hasher.HashPassword(uporabnik, zahteva.NovoGeslo);

            // 6. Shranimo novo geslo
            await baza.SaveChangesAsync();

            return Ok("Geslo je bilo uspešno spremenjeno.");
        }
    }
}
