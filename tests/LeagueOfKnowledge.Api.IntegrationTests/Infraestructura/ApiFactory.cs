using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

/// <summary>
/// Levanta la Api en memoria con <see cref="PruebasController"/> agregado, para poder
/// ejercitar el pipeline (versionado, errores, rate limiting) antes de que existan endpoints reales.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(PruebasController).Assembly));
    }
}
