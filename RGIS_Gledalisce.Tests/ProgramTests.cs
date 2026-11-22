
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RGIS_Gledalisce.Tests;

[TestClass]
public class ProgramTests
{
    [TestMethod]
    public async Task Test_Program_AplikacijaSeZazene()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
            });

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });

        var response = await client.GetAsync("/api/deploy-test");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var vsebina = await response.Content.ReadAsStringAsync();

        StringAssert.Contains(vsebina, "CD deployment successful");
    }


    [TestMethod]
    public async Task Test_Program_RazvojnoOkolje()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
            });

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
