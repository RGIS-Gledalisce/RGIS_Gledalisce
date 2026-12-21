using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Security.Claims;
using System.Text.RegularExpressions;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using RGIS_Gledalisce.Utils;
using RGIS_Gledalisce.Zahteve;

namespace RGIS_Gledalisce.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/placilo")]
    public class PlaciloController : ControllerBase
    {
        private readonly BazaContext baza;
        private readonly PotrditveniPredal? potrditve;

        public PlaciloController(BazaContext _baza,
            PotrditveniPredal? _potrditve = null)
        {
            baza = _baza;
            potrditve = _potrditve;
        }

        [HttpPost]
        public async Task<IActionResult> IzvediPlacilo(
            PlaciloZahteva? vnos)
        {
            if (!int.TryParse(User.FindFirstValue(
                ClaimTypes.NameIdentifier), out int uporabnikId)
                || uporabnikId <= 0)
            {
                return Unauthorized();
            }

            if (vnos == null
                || string.IsNullOrWhiteSpace(vnos.ImetnikKartice)
                || string.IsNullOrWhiteSpace(vnos.StevilkaKartice)
                || string.IsNullOrWhiteSpace(vnos.DatumVeljavnosti)
                || string.IsNullOrWhiteSpace(vnos.Cvv))
            {
                return BadRequest("Izpolni vsa obvezna polja.");
            }

            if (!VeljavnaStevilkaKartice(vnos.StevilkaKartice))
            {
                return BadRequest("Neveljavna stevilka kartice.");
            }

            if (!VeljavenDatum(vnos.DatumVeljavnosti))
            {
                return BadRequest("Neveljaven ali pretecen datum kartice.");
            }

            if (!Regex.IsMatch(vnos.Cvv, @"\A[0-9]{3,4}\z"))
            {
                return BadRequest("Neveljavna varnostna koda.");
            }

            try
            {
                await using var transakcija =
                    await baza.Database.BeginTransactionAsync();

                var kupec = await baza.Uporabniki.FirstOrDefaultAsync(u =>
                    u.Id == uporabnikId && u.Aktiven);

                if (kupec == null)
                {
                    return Unauthorized();
                }

                DateTime zdaj = DateTime.Now;

                var rezervacije = await baza.ZacasneRezervacije
                    .Where(r => r.UporabnikId == uporabnikId
                        && r.PotekaOb > zdaj)
                    .ToListAsync();

                if (rezervacije.Count == 0)
                {
                    return BadRequest("Kosarica je prazna.");
                }

                var vrsteDvoran = await baza.VrsteDvoran.ToListAsync();

                var nakup = new Nakup
                {
                    UporabnikId = uporabnikId,
                    DatumNakupa = zdaj,
                    Skupaj = 0
                };

                var termini = new List<Termin>();

                foreach (var skupina in rezervacije.GroupBy(
                    r => r.TerminId))
                {
                    var termin = await baza.Termini.FindAsync(
                        skupina.Key);

                    if (termin == null || termin.Odpovedan || termin.Zacetek <= zdaj)
                    {
                        return Conflict("Termin ni vec na voljo.");
                    }

                    var predstava = await baza.Predstave.FindAsync(
                        termin.PredstavaId);

                    if (predstava == null || !predstava.Aktivna
                        || predstava.Cena == null
                        || predstava.Cena < 0)
                    {
                        return Conflict("Predstava ni na voljo za nakup.");
                    }

                    if (skupina.Count() >
                        termin.Kapaciteta - termin.ProdaneKarte)
                    {
                        return Conflict("Ni dovolj prostih sedezev.");
                    }

                    var zasedeni = await baza.ZasedeniSedezi
                        .Where(z => z.TerminId == termin.Id)
                        .ToListAsync();

                    foreach (var rezervacija in skupina)
                    {
                        if (zasedeni.Any(z =>
                            z.Vrsta == rezervacija.Vrsta
                            && z.Sedez == rezervacija.Sedez))
                        {
                            return Conflict("Izbrani sedez je ze zaseden.");
                        }

                        var vrstaDvorane = vrsteDvoran.FirstOrDefault(v =>
                            string.Equals(v.Dvorana, termin.Dvorana.Trim(),
                                StringComparison.OrdinalIgnoreCase)
                            && v.StevilkaVrste == rezervacija.Vrsta);

                        if (vrstaDvorane == null
                            || rezervacija.Sedez < 1
                            || rezervacija.Sedez > vrstaDvorane.SteviloSedezev)
                        {
                            return Conflict("Neveljaven sedez.");
                        }

                        var podatki = Cenik.PopustZaKarto(
                            rezervacija.VrstaKarte);

                        if (podatki == null
                            || vrstaDvorane.Kategorija is not
                                ("VIP" or "Parter" or "Balkon"))
                        {
                            return Conflict("Cene karte ni mogoce izracunati.");
                        }

                        decimal cenaSedeza = Cenik.CenaSedeza(
                            predstava.Cena,
                            vrstaDvorane.Kategorija)!.Value;

                        decimal cena = Math.Round(
                            cenaSedeza * (100 - podatki.Value.Popust) / 100,
                            2, MidpointRounding.AwayFromZero);

                        nakup.Karte.Add(new KupljenaKarta
                        {
                            TerminId = termin.Id,
                            ImePredstave = predstava.Ime,
                            Zacetek = termin.Zacetek,
                            Dvorana = termin.Dvorana,
                            Vrsta = rezervacija.Vrsta,
                            Sedez = rezervacija.Sedez,
                            VrstaKarte = rezervacija.VrstaKarte,
                            Cena = cena
                        });

                        nakup.Skupaj += cena;
                    }

                    termini.Add(termin);
                }

                foreach (var karta in nakup.Karte)
                {
                    baza.ZasedeniSedezi.Add(new ZasedenSedez
                    {
                        TerminId = karta.TerminId!.Value,
                        Vrsta = karta.Vrsta,
                        Sedez = karta.Sedez
                    });
                }

                foreach (var termin in termini)
                {
                    termin.ProdaneKarte += nakup.Karte.Count(
                        k => k.TerminId == termin.Id);
                }

                baza.Nakupi.Add(nakup);
                baza.ZacasneRezervacije.RemoveRange(rezervacije);

                await baza.SaveChangesAsync();
                await transakcija.CommitAsync();

                // 28 Potrditev nakupa: e-posta se poslje samo po uspesnem placilu
                potrditve?.Poslji(kupec.Email, nakup);

                return Ok(new
                {
                    Sporocilo = "Placilo je uspesno.",
                    PlaciloUspesno = true,
                    Simulirano = true,
                    NakupId = nakup.Id,
                    nakup.DatumNakupa,
                    nakup.Skupaj,
                    SteviloKart = nakup.Karte.Count,
                    Potrditev = PotrditevNakupa.Povzetek(nakup),
                    PotrditevPoslana = potrditve != null
                });
            }
            catch (DbUpdateException)
            {
                return Conflict("Nakupa ni bilo mogoce zakljuciti.");
            }
            catch (SqliteException e) when (
                e.SqliteErrorCode == 5 || e.SqliteErrorCode == 6)
            {
                return Conflict("Nakupa ni bilo mogoce zakljuciti.");
            }
        }

        private static bool VeljavnaStevilkaKartice(string stevilka)
        {
            stevilka = stevilka.Trim()
                .Replace(" ", "")
                .Replace("-", "");

            if (!Regex.IsMatch(stevilka, @"\A[0-9]{13,19}\z")
                || stevilka.Distinct().Count() == 1)
            {
                return false;
            }

            int vsota = 0;
            bool podvoji = false;

            for (int i = stevilka.Length - 1; i >= 0; i--)
            {
                int cifra = stevilka[i] - '0';

                if (podvoji)
                {
                    cifra *= 2;

                    if (cifra > 9)
                    {
                        cifra -= 9;
                    }
                }

                vsota += cifra;
                podvoji = !podvoji;
            }

            return vsota % 10 == 0;
        }

        private static bool VeljavenDatum(string datum)
        {
            var zapis = Regex.Match(
                datum.Trim(),
                @"\A([0-9]{2})/([0-9]{2}|[0-9]{4})\z");

            if (!zapis.Success)
            {
                return false;
            }

            int mesec = int.Parse(zapis.Groups[1].Value);
            int leto = int.Parse(zapis.Groups[2].Value);

            if (zapis.Groups[2].Value.Length == 2)
            {
                leto += 2000;
            }

            if (mesec < 1 || mesec > 12)
            {
                return false;
            }

            DateTime zdaj = DateTime.Now;

            return leto > zdaj.Year
                || (leto == zdaj.Year && mesec >= zdaj.Month);
        }
    }
}