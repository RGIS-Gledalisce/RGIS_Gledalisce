using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using RGIS_Gledalisce.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;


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
    }
}
