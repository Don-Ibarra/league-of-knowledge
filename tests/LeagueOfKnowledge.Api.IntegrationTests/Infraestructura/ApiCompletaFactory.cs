using LeagueOfKnowledge.Api.IntegrationTests.Persistencia;
using LeagueOfKnowledge.Api.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

/// <summary>
/// La Api real con su worker, contra una base PostgreSQL propia (ya migrada) y Riot simulado con WireMock.
/// </summary>
public sealed class ApiCompletaFactory(
    BaseDeDatosDePrueba baseDeDatos,
    RiotFalso riot,
    Action<IServiceCollection>? servicios = null,
    IReadOnlyDictionary<string, string>? ajustes = null) : WebApplicationFactory<Program>
{
    public const string ClaveAdmin = "clave-admin-de-prueba-larga";

    public BaseDeDatosDePrueba BaseDeDatos { get; } = baseDeDatos;

    public HttpClient ClienteAdmin()
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Add(AdminKeyAuthenticationHandler.HeaderName, ClaveAdmin);
        return cliente;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:LeagueOfKnowledge", BaseDeDatos.ConnectionString);
        builder.UseSetting("Admin:ApiKey", ClaveAdmin);
        builder.UseSetting("Riot:ApiKey", RiotFalso.Clave);
        builder.UseSetting("Riot:RegionalBaseUrl", riot.Url.ToString());
        builder.UseSetting("Riot:PlatformBaseUrl", riot.Url.ToString());
        builder.UseSetting("Riot:TransientRetryBaseDelay", "00:00:00.010");
        builder.UseSetting("DataDragon:BaseUrl", riot.Url.ToString());
        foreach (var (clave, valor) in ajustes ?? new Dictionary<string, string>())
        {
            builder.UseSetting(clave, valor);
        }

        if (servicios is not null)
        {
            builder.ConfigureTestServices(servicios);
        }
    }
}
