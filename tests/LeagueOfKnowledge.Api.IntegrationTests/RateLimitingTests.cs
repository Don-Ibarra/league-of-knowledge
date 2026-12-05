using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

namespace LeagueOfKnowledge.Api.IntegrationTests;

public class RateLimitingTests
{
    [Fact]
    public async Task Superar_el_limite_global_devuelve_429_con_ProblemDetails_y_Retry_After()
    {
        await using var factory = new ApiFactory().WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:GlobalPermitLimitPerMinute", "2"));
        var cliente = factory.CreateClient();

        await cliente.GetAsync("/api/v1/pruebas/ok");
        await cliente.GetAsync("/api/v1/pruebas/ok");
        var rechazada = await cliente.GetAsync("/api/v1/pruebas/ok");

        rechazada.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rechazada.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        rechazada.Headers.RetryAfter.Should().NotBeNull();
        var problema = await rechazada.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("title").GetString().Should().Be("Demasiadas solicitudes");
    }

    [Fact]
    public async Task Los_health_checks_no_se_limitan()
    {
        await using var factory = new ApiFactory().WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:GlobalPermitLimitPerMinute", "1"));
        var cliente = factory.CreateClient();

        var respuestas = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            respuestas.Add((await cliente.GetAsync("/health/live")).StatusCode);
        }

        respuestas.Should().AllBeEquivalentTo(HttpStatusCode.OK);
    }
}
