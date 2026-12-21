using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Utils;

namespace RGIS_Gledalisce.Controllers
{
    // 28 Potrditev nakupa: ponoven prikaz povzetka zakljucenega nakupa
    [ApiController]
    [Authorize]
    [Route("api/nakup")]
    public class NakupController : ControllerBase
    {
        private readonly BazaContext baza;

        public NakupController(BazaContext _baza)
        {
            baza = _baza;
        }

        [HttpGet("{id:int}/potrditev")]
        public async Task<IActionResult> Potrditev(int id)
        {
            if (!int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier),
                out int uporabnikId) || uporabnikId <= 0)
            {
                return Unauthorized();
            }

            var nakup = await baza.Nakupi
                .Include(n => n.Karte)
                .FirstOrDefaultAsync(n => n.Id == id);

            if (nakup == null)
            {
                return NotFound("Nakup ne obstaja.");
            }

            if (nakup.UporabnikId != uporabnikId)
            {
                return Forbid();
            }

            return Ok(PotrditevNakupa.Povzetek(nakup));
        }
    }
}
