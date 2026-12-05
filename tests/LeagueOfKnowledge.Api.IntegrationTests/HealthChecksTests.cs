using System.Net;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Infrastructure;

namespace LeagueOfKnowledge.Api.IntegrationTests;

public class HealthChecksTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Live_responde_200_sin_base_de_datos()
    {
        await using var factory = new ApiFactory();

        var respuesta = await factory.CreateClient().GetAsync("/health/live");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_responde_200_cuando_llega_a_PostgreSQL()
    {
        await using var factory = new ApiFactory().WithWebHostBuilder(builder =>
            builder.UseSetting($"ConnectionStrings:{DependencyInjection.ConnectionStringName}", postgres.ConnectionString));

        var respuesta = await factory.CreateClient().GetAsync("/health/ready");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_responde_503_sin_cadena_de_conexion()
    {
        await using var factory = new ApiFactory();

        var respuesta = await factory.CreateClient().GetAsync("/health/ready");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }
}
