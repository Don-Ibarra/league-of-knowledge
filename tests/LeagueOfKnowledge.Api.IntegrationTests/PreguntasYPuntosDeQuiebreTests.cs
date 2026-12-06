using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Api.IntegrationTests.Persistencia;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

namespace LeagueOfKnowledge.Api.IntegrationTests;

/// <summary>RF-13 contra la Api real y PostgreSQL, con las 8 partidas reales ya guardadas.</summary>
public sealed class PreguntasYPuntosDeQuiebreTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly RiotFalso _riot = new();
    private readonly List<ApiCompletaFactory> _apis = [];
    private BaseDeDatosDePrueba _bd = null!;
    private Guid _cuentaId;

    public async Task InitializeAsync()
    {
        _bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = TrackedAccount.Register(RiotFixtures.CuentaPuuid, RiotId.Parse("DON IBARRA#TAXI"), Platform.LA2, DateTimeOffset.UtcNow);
        _cuentaId = cuenta.Id;
        await using var contexto = _bd.NuevoContexto();
        new AccountRepository(contexto).Add(cuenta);
        var partidas = new MatchRepository(contexto);
        foreach (var partida in RiotFixtures.CargarTodas())
        {
            partidas.Add(partida, RiotFalso.Fixture("matches", partida.Id.Value), null, DateTimeOffset.UtcNow);
        }

        await contexto.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var api in _apis)
        {
            await api.DisposeAsync();
        }

        _riot.Dispose();
    }

    private HttpClient Cliente()
    {
        var api = new ApiCompletaFactory(_bd, _riot);
        _apis.Add(api);
        return api.CreateClient();
    }

    [Fact]
    public async Task Los_puntos_de_quiebre_piden_al_menos_60_partidas()
    {
        var resultado = await Cliente().GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{_cuentaId}/break-points");

        (resultado.GetProperty("games").GetInt32(), resultado.GetProperty("minimumGames").GetInt32()).Should().Be((7, 60));
        resultado.GetProperty("points").GetArrayLength().Should().Be(0);
    }
}
