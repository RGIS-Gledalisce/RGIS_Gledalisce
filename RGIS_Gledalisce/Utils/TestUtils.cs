
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Controllers;

namespace RGIS_Gledalisce.Utils
{
    public static class TestUtils
    {
        public static RegistracijaController UstvariAvtenticiranController(
            BazaContext baza, int uporabnikId)
        {
            var controller = new RegistracijaController(baza);

            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    uporabnikId.ToString())
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };

            return controller;
        }

        public static RegistracijaController UstvariNeavtenticiranController(
            BazaContext baza)
        {
            var controller = new RegistracijaController(baza);

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            };

            return controller;
        }
    }
}
