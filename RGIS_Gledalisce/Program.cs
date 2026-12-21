using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using RGIS_Gledalisce.Data;
using RGIS_Gledalisce.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using RGIS_Gledalisce.Utils;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<BazaContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TestniPredal>();
builder.Services.AddSingleton<PotrditveniPredal>();
builder.Services.AddSingleton<ObvestilniPredal>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Events.OnValidatePrincipal = async context =>
        {
            var principal = context.Principal!;
            var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);

            var baza = context.HttpContext.RequestServices
                .GetRequiredService<BazaContext>();

            int.TryParse(id, out int uporabnikId);
            var uporabnik = await baza.Uporabniki.AsNoTracking()
                .SingleOrDefaultAsync(u => u.Id == uporabnikId && u.Aktiven);

            if (uporabnik == null || principal.FindFirstValue("verzijaGesla") != uporabnik.VerzijaGesla())
            {
                context.RejectPrincipal();

                await context.HttpContext.SignOutAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };

        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = 401;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = 403;
            return Task.CompletedTask;
        };
    });

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    var kljuc = app.Configuration["TestniPredalKljuc"];
    if (!string.IsNullOrWhiteSpace(kljuc))
    {
        app.MapGet("/api/testni-predal", (HttpContext http, string email, TestniPredal predal) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (http.Request.Headers["X-Testni-Kljuc"] != kljuc)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(new { koda = predal.Preberi(email.Trim().ToLowerInvariant()) });
        });

        // Potrditvena e-sporocila o nakupu (28 Potrditev nakupa)
        app.MapGet("/api/testni-predal/potrditve", (HttpContext http, string email, PotrditveniPredal predal) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (http.Request.Headers["X-Testni-Kljuc"] != kljuc)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(predal.Preberi(email));
        });
        app.MapGet("/api/testni-predal/termini", (HttpContext http, string email, ObvestilniPredal predal) =>
        {
            http.Response.Headers.CacheControl = "no-store";

            if (http.Request.Headers["X-Testni-Kljuc"] != kljuc)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(predal.Preberi(email));
        });
    }
}

app.UseHttpsRedirection();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/deploy-test", () => new
{
    message = "CD deployment successful",
    version = "1.0"
});

app.Run();

public partial class Program { }
