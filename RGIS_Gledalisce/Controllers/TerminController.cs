
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Route("api/termin")]
    public class TerminController : ControllerBase
    {
        private readonly BazaContext baza;
        private readonly ObvestilniPredal? obvestila;

        public TerminController(BazaContext _baza, ObvestilniPredal? _obvestila = null)
        {
            this.baza = _baza;
            obvestila = _obvestila;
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
                    termin.Dvorana,
                    termin.Odpovedan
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
                    && !termin.Odpovedan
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

            if (termin.Odpovedan)
            {
                return Conflict("Termin je odpovedan.");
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

            if (await JeDvoranaZasedena(dvorana, zacetek, predstava.Dolzina))
            {
                return Conflict("Dvorana je v tem terminu ze zasedena.");
            }

            Termin novTermin = new Termin();
            novTermin.PredstavaId = vnos.PredstavaId;
            novTermin.Zacetek = zacetek;
            novTermin.Dvorana = dvorana;

            // Kapaciteta je stevilo sedezev v dvorani (ce postavitev obstaja)
            string dvoranaMale = dvorana.ToLower();

            int steviloSedezev = await baza.VrsteDvoran
                .Where(v => v.Dvorana.ToLower() == dvoranaMale)
                .SumAsync(v => v.SteviloSedezev);

            if (steviloSedezev > 0)
            {
                novTermin.Kapaciteta = steviloSedezev;
            }

            baza.Termini.Add(novTermin);
            await baza.SaveChangesAsync();

            return Ok(novTermin);
        }
        [Authorize(Roles = "Administrator")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> SpremeniTermin(
    int id, SpremembaTerminaZahteva vnos)
        {
            await using var transakcija = await baza.Database.BeginTransactionAsync();

            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (termin.Odpovedan)
            {
                return Conflict("Termin je odpovedan.");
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

            if (zacetek <= DateTime.Now)
            {
                return BadRequest("Novi termin mora biti v prihodnosti.");
            }

            var predstava = await baza.Predstave.FindAsync(termin.PredstavaId);

            if (predstava == null)
            {
                return NotFound("Predstava ne obstaja.");
            }

            if (await JeDvoranaZasedena(
                termin.Dvorana, zacetek, predstava.Dolzina, id))
            {
                return Conflict("Dvorana je v tem terminu ze zasedena.");
            }

            if (termin.Zacetek == zacetek)
            {
                return Ok(termin);
            }

            DateTime stariZacetek = termin.Zacetek;

            var prejemniki = await PrejemnikiObvestila(id);

            var karte = await baza.KupljeneKarte
                .Where(k => k.TerminId == id && !k.Preklicana)
                .ToListAsync();

            foreach (var karta in karte)
            {
                karta.Zacetek = zacetek;
            }

            termin.Zacetek = zacetek;

            await baza.SaveChangesAsync();
            await transakcija.CommitAsync();

            foreach (string email in prejemniki)
            {
                obvestila?.Poslji(email, id, predstava.Ime,
                    stariZacetek, zacetek);
            }

            return Ok(termin);
        }
        private async Task<List<string>> PrejemnikiObvestila(int id)
        {
            return await (
                from karta in baza.KupljeneKarte
                join nakup in baza.Nakupi
                    on karta.NakupId equals nakup.Id
                join uporabnik in baza.Uporabniki
                    on nakup.UporabnikId equals (int?)uporabnik.Id
                where karta.TerminId == id && !karta.Preklicana
                select uporabnik.Email
            ).Distinct().ToListAsync();
        }
        [Authorize(Roles = "Administrator")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> OdpovejTermin(int id)
        {
            await using var transakcija = await baza.Database.BeginTransactionAsync();

            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (termin.Odpovedan)
            {
                return Conflict("Termin je ze odpovedan.");
            }

            var predstava = await baza.Predstave.FindAsync(termin.PredstavaId);

            var prejemniki = await PrejemnikiObvestila(id);

            var karte = await baza.KupljeneKarte
                .Where(k => k.TerminId == id && !k.Preklicana)
                .ToListAsync();

            foreach (var karta in karte)
            {
                karta.Preklicana = true;
            }

            termin.Odpovedan = true;

            var rezervacije = await baza.ZacasneRezervacije
                .Where(r => r.TerminId == id)
                .ToListAsync();

            baza.ZacasneRezervacije.RemoveRange(rezervacije);

            await baza.SaveChangesAsync();
            await transakcija.CommitAsync();

            foreach (string email in prejemniki)
            {
                obvestila?.Poslji(email, id, predstava?.Ime ?? "Predstava",
                    termin.Zacetek, null);
            }

            return Ok(termin);
        }

        private async Task<bool> JeDvoranaZasedena(
            string dvorana, DateTime zacetek, int dolzina,
            int izkljuciTerminId = 0)
        {
            DateTime konec = zacetek.AddMinutes(dolzina);

            var termini = await (
                from termin in baza.Termini
                join p in baza.Predstave
                    on termin.PredstavaId equals p.Id
                where !termin.Odpovedan && termin.Id != izkljuciTerminId
                select new
                {
                    termin.Zacetek,
                    termin.Dvorana,
                    p.Dolzina
                }).ToListAsync();

            return termini.Any(t =>
                string.Equals(t.Dvorana, dvorana,
                    StringComparison.OrdinalIgnoreCase)
                && zacetek < t.Zacetek.AddMinutes(t.Dolzina)
                && konec > t.Zacetek);
        }
        [HttpGet("{id:int}/dvorana")]
        public async Task<IActionResult> PrikaziDvorano(int id)
        {
            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (termin.Odpovedan)
            {
                return Conflict("Termin je odpovedan.");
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

            var rezervirani = await RezerviraniSedezi(id, TrenutniUporabnikId());

            var osnovnaCena = await baza.Predstave
                .Where(p => p.Id == termin.PredstavaId)
                .Select(p => p.Cena)
                .SingleOrDefaultAsync();

            var nacrt = vrste.Select(v => new
            {
                Vrsta = v.StevilkaVrste,
                v.Kategorija,
                Cena = Cenik.CenaSedeza(osnovnaCena, v.Kategorija),
                Sedezi = Enumerable.Range(1, v.SteviloSedezev)
                    .Select(s => new
                    {
                        Stevilka = s,
                        Zaseden = zasedeni.Contains((v.StevilkaVrste, s)),
                        Rezerviran = rezervirani.Contains((v.StevilkaVrste, s))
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

            var (napaka, izbrani) = await PreveriSedeze(
                termin, vnos, TrenutniUporabnikId());

            if (napaka != null)
            {
                return napaka;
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

        [Authorize]
        [HttpPost("{id:int}/vrste-kart")]
        public async Task<IActionResult> IzracunajKarte(int id, VrsteKartZahteva vnos)
        {
            var termin = await baza.Termini.FindAsync(id);
            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            if (vnos.Sedezi == null || vnos.Sedezi.Any(s => s == null))
            {
                return BadRequest("Neveljaven seznam sedežev.");
            }

            var izbira = new IzbiraSedezevZahteva { Sedezi = vnos.Sedezi.ToList<SedezZahteva>() };
            var (napaka, _) = await PreveriSedeze(termin, izbira, TrenutniUporabnikId());
            if (napaka != null)
            {
                return napaka;
            }

            var predstava = await baza.Predstave.FindAsync(termin.PredstavaId);
            if (predstava?.Cena == null)
            {
                return BadRequest("Cena predstave še ni določena.");
            }

            string dvorana = termin.Dvorana.Trim().ToLower();
            var kategorije = await baza.VrsteDvoran
                .Where(v => v.Dvorana.ToLower() == dvorana)
                .ToDictionaryAsync(v => v.StevilkaVrste, v => v.Kategorija);

            var karte = new List<object>();
            decimal skupaj = 0;
            foreach (var s in vnos.Sedezi)
            {
                string vrstaKarte = string.IsNullOrWhiteSpace(s.VrstaKarte)
                    ? "redna" : s.VrstaKarte.Trim().ToLowerInvariant();
                var podatki = Cenik.PopustZaKarto(vrstaKarte);
                if (podatki == null)
                {
                    return BadRequest("Neveljavna vrsta karte.");
                }

                var (popust, pogoj) = podatki.Value;
                string kategorija = kategorije[s.Vrsta];
                decimal cenaSedeza = Cenik.CenaSedeza(predstava.Cena, kategorija)!.Value;
                decimal cena = Math.Round(cenaSedeza * (100 - popust) / 100, 2, MidpointRounding.AwayFromZero);
                skupaj += cena;
                karte.Add(new
                {
                    s.Vrsta, s.Sedez, Kategorija = kategorija, VrstaKarte = vrstaKarte,
                    CenaSedeza = cenaSedeza, Popust = popust, Cena = cena, Pogoj = pogoj
                });
            }

            return Ok(new { TerminId = id, Karte = karte, Skupaj = skupaj });
        }

        // 24 Zacasna rezervacija: izbrani sedezi so med nakupom zadrzani
        // za ZacasnaRezervacija.TrajanjeMinut minut.
        [Authorize]
        [HttpPost("{id:int}/rezervacija")]
        public async Task<IActionResult> ZacasnoRezerviraj(int id, IzbiraSedezevZahteva vnos)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            var termin = await baza.Termini.FindAsync(id);

            if (termin == null)
            {
                return NotFound("Termin ne obstaja.");
            }

            var (napaka, izbrani) = await PreveriSedeze(termin, vnos, uporabnikId);

            if (napaka != null)
            {
                return napaka;
            }

            DateTime zdaj = DateTime.Now;

            // Pocisti potekle rezervacije in prejsnjo rezervacijo uporabnika
            // za ta termin (nova izbira jo nadomesti).
            var odstrani = await baza.ZacasneRezervacije
                .Where(r => r.TerminId == id
                    && (r.PotekaOb <= zdaj || r.UporabnikId == uporabnikId))
                .ToListAsync();

            baza.ZacasneRezervacije.RemoveRange(odstrani);

            DateTime potekaOb = zdaj.AddMinutes(ZacasnaRezervacija.TrajanjeMinut);

            foreach (var (vrsta, sedez) in izbrani)
            {
                baza.ZacasneRezervacije.Add(new ZacasnaRezervacija
                {
                    TerminId = id,
                    UporabnikId = uporabnikId.Value,
                    Vrsta = vrsta,
                    Sedez = sedez,
                    PotekaOb = potekaOb
                });
            }

            try
            {
                await baza.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Nekdo drug je iste sedeze rezerviral v istem trenutku.
                return Conflict("Nekateri izbrani sedezi so bili pravkar rezervirani.");
            }

            return Ok(new
            {
                TerminId = id,
                PotekaOb = potekaOb,
                TrajanjeMinut = ZacasnaRezervacija.TrajanjeMinut,
                SteviloSedezev = izbrani.Count,
                Sedezi = izbrani
                    .OrderBy(s => s.Vrsta)
                    .ThenBy(s => s.Sedez)
                    .Select(s => new { s.Vrsta, s.Sedez }),
                Sporocilo = $"Sedezi so rezervirani za {ZacasnaRezervacija.TrajanjeMinut} minut."
            });
        }

        [Authorize]
        [HttpGet("{id:int}/rezervacija")]
        public async Task<IActionResult> VrniRezervacijo(int id)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            DateTime zdaj = DateTime.Now;

            var rezervacije = await baza.ZacasneRezervacije
                .Where(r => r.TerminId == id
                    && r.UporabnikId == uporabnikId
                    && r.PotekaOb > zdaj)
                .OrderBy(r => r.Vrsta)
                .ThenBy(r => r.Sedez)
                .ToListAsync();

            if (rezervacije.Count == 0)
            {
                return NotFound("Za ta termin nimas aktivne rezervacije.");
            }

            DateTime potekaOb = rezervacije.Min(r => r.PotekaOb);

            return Ok(new
            {
                TerminId = id,
                PotekaOb = potekaOb,
                PreostaloSekund = (int)Math.Max(0, (potekaOb - zdaj).TotalSeconds),
                SteviloSedezev = rezervacije.Count,
                Sedezi = rezervacije.Select(r => new { r.Vrsta, r.Sedez })
            });
        }

        [Authorize]
        [HttpDelete("{id:int}/rezervacija")]
        public async Task<IActionResult> SprostiRezervacijo(int id)
        {
            int? uporabnikId = TrenutniUporabnikId();

            if (uporabnikId == null)
            {
                return Unauthorized();
            }

            var rezervacije = await baza.ZacasneRezervacije
                .Where(r => r.TerminId == id && r.UporabnikId == uporabnikId)
                .ToListAsync();

            if (rezervacije.Count == 0)
            {
                return NotFound("Za ta termin nimas rezervacije.");
            }

            baza.ZacasneRezervacije.RemoveRange(rezervacije);
            await baza.SaveChangesAsync();

            return NoContent();
        }

        private int? TrenutniUporabnikId()
        {
            string? vrednost = User?.FindFirstValue(ClaimTypes.NameIdentifier);

            return int.TryParse(vrednost, out int uporabnikId)
                ? uporabnikId
                : null;
        }

        // Sedezi, ki jih ima drug uporabnik trenutno zacasno rezervirane.
        private async Task<HashSet<(int Vrsta, int Sedez)>> RezerviraniSedezi(
            int terminId, int? uporabnikId)
        {
            DateTime zdaj = DateTime.Now;

            return (await baza.ZacasneRezervacije
                .Where(r => r.TerminId == terminId
                    && r.PotekaOb > zdaj
                    && r.UporabnikId != uporabnikId)
                .ToListAsync())
                .Select(r => (r.Vrsta, r.Sedez))
                .ToHashSet();
        }

        // Skupna preverba za izbiro sedezev in zacasno rezervacijo.
        private async Task<(IActionResult? Napaka, List<(int Vrsta, int Sedez)> Izbrani)>
            PreveriSedeze(Termin termin, IzbiraSedezevZahteva vnos, int? uporabnikId)
        {
            var prazno = new List<(int Vrsta, int Sedez)>();

            if (termin.Odpovedan)
            {
                return (Conflict("Termin je odpovedan."), prazno);
            }

            if (termin.Zacetek <= DateTime.Now)
            {
                return (BadRequest("Termin je ze potekel."), prazno);
            }

            if (vnos.Sedezi == null || vnos.Sedezi.Count == 0)
            {
                return (BadRequest("Izberi vsaj en sedez."), prazno);
            }

            var izbrani = vnos.Sedezi
                .Select(s => (s.Vrsta, s.Sedez))
                .ToList();

            if (izbrani.Distinct().Count() != izbrani.Count)
            {
                return (BadRequest("Isti sedez je izbran veckrat."), prazno);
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
                    return (BadRequest($"Sedez {sedez} v vrsti {vrsta} ne obstaja."), prazno);
                }
            }

            var zasedeni = (await baza.ZasedeniSedezi
                .Where(z => z.TerminId == termin.Id)
                .ToListAsync())
                .Select(z => (z.Vrsta, z.Sedez))
                .ToHashSet();

            var zasedeniIzbrani = izbrani
                .Where(s => zasedeni.Contains(s))
                .ToList();

            if (zasedeniIzbrani.Count > 0)
            {
                return (Conflict(new
                {
                    Sporocilo = "Nekateri izbrani sedezi so ze zasedeni.",
                    Sedezi = zasedeniIzbrani.Select(s => new { s.Vrsta, s.Sedez })
                }), prazno);
            }

            var rezervirani = await RezerviraniSedezi(termin.Id, uporabnikId);

            var rezerviraniIzbrani = izbrani
                .Where(s => rezervirani.Contains(s))
                .ToList();

            if (rezerviraniIzbrani.Count > 0)
            {
                return (Conflict(new
                {
                    Sporocilo = "Nekateri izbrani sedezi so zacasno rezervirani.",
                    Sedezi = rezerviraniIzbrani.Select(s => new { s.Vrsta, s.Sedez })
                }), prazno);
            }

            return (null, izbrani);
        }
    }
}
