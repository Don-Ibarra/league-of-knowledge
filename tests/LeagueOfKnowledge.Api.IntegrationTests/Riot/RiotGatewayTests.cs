using System.Diagnostics;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace LeagueOfKnowledge.Api.IntegrationTests.Riot;

/// <summary>El <see cref="IRiotGateway"/> real, con sus handlers (rate limit, 429, reintentos), contra un doble de Riot.</summary>
public sealed class RiotGatewayTests : IDisposable
{
    private static readonly RiotId Cuenta = RiotId.Parse("DON IBARRA#TAXI");
    private static readonly Puuid Puuid = RiotFixtures.CuentaPuuid;

    private readonly RiotFalso _riot = new();
    private readonly List<ServiceProvider> _proveedores = [];

    private IRiotGateway Gateway(params (string Clave, string Valor)[] configuracion)
    {
        var valores = new Dictionary<string, string?>
        {
            ["Riot:ApiKey"] = RiotFalso.Clave,
            ["Riot:RegionalBaseUrl"] = _riot.Url.ToString(),
            ["Riot:PlatformBaseUrl"] = _riot.Url.ToString(),
            ["Riot:TransientRetryBaseDelay"] = "00:00:00.010",
        };
        foreach (var (clave, valor) in configuracion)
        {
            valores[clave] = valor;
        }

        var servicios = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(valores).Build());
        servicios.AddInfrastructure();
        var proveedor = servicios.BuildServiceProvider();
        _proveedores.Add(proveedor);
        return proveedor.GetRequiredService<IRiotGateway>();
    }

    [Fact]
    public async Task Resuelve_la_cuenta_con_la_clave_y_un_User_Agent_propio()
    {
        _riot.ServirFixtures();

        var cuenta = await Gateway().FindAccountAsync(Cuenta, default);

        cuenta.Should().Be(new RiotAccount(Puuid, Cuenta));
        var pedido = _riot.Servidor.LogEntries.Single().RequestMessage!;
        pedido.Headers!["X-Riot-Token"].Should().Equal(RiotFalso.Clave);
        pedido.Headers["User-Agent"].Single().Should().StartWith("LeagueOfKnowledge/");
        Uri.UnescapeDataString(pedido.AbsolutePath).Should().Be("/riot/account/v1/accounts/by-riot-id/DON IBARRA/TAXI");
    }

    [Fact]
    public async Task Una_cuenta_inexistente_devuelve_null()
    {
        (await Gateway().FindAccountAsync(Cuenta, default)).Should().BeNull();
    }

    [Fact]
    public async Task Pide_los_ids_de_la_cola_desde_la_fecha_con_paginado()
    {
        _riot.ServirFixtures();
        var desde = new DateTimeOffset(2025, 12, 5, 0, 0, 0, TimeSpan.Zero);

        var ids = await Gateway().GetRankedMatchIdsAsync(Puuid, Queue.Solo, desde, 0, 100, default);

        ids.Should().Equal(new MatchId("LA2_9000000008"));
        var consulta = _riot.Servidor.LogEntries.Single().RequestMessage!.Query!;
        consulta["queue"].Should().Equal("420");
        consulta["startTime"].Should().Equal(desde.ToUnixTimeSeconds().ToString());
        consulta["count"].Should().Equal("100");
    }

    [Fact]
    public async Task Sin_timeline_devuelve_null_y_sin_partida_falla_con_NotFound()
    {
        var gateway = Gateway();

        (await gateway.GetTimelineJsonAsync(new MatchId("LA2_1"), default)).Should().BeNull();
        var accion = () => gateway.GetMatchJsonAsync(new MatchId("LA2_1"), default);
        (await accion.Should().ThrowAsync<RiotGatewayException>()).Which.Failure.Should().Be(RiotFailure.NotFound);
    }

    [Fact]
    public async Task Traduce_las_entradas_de_League_V4_a_colas_ranked()
    {
        _riot.Json("/lol/league/v4/entries/by-puuid/*", new object[]
        {
            new { queueType = "RANKED_SOLO_5x5", tier = "GOLD", rank = "II", leaguePoints = 10, wins = 5, losses = 4 },
            new { queueType = "RANKED_FLEX_SR", tier = "MASTER", rank = "I", leaguePoints = 120, wins = 70, losses = 60 },
            new { queueType = "CHERRY", tier = "GOLD", rank = "I", leaguePoints = 0, wins = 1, losses = 1 },
        });

        var entradas = await Gateway().GetRankEntriesAsync(Puuid, Platform.LA2, default);

        entradas.Should().Equal(
            new RankEntry(Queue.Solo, Tier.Gold, Division.II, 10, 5, 4),
            new RankEntry(Queue.Flex, Tier.Master, null, 120, 70, 60));
    }

    [Fact]
    public async Task Un_403_de_Riot_es_una_clave_invalida_o_vencida()
    {
        _riot.Json("/riot/account/v1/*", new { status = new { message = "Forbidden", status_code = 403 } }, status: 403);

        var accion = () => Gateway().FindAccountAsync(Cuenta, default);

        var error = (await accion.Should().ThrowAsync<RiotGatewayException>()).Which;
        error.Failure.Should().Be(RiotFailure.InvalidApiKey);
        error.Message.Should().NotContain(RiotFalso.Clave);
    }

    [Fact]
    public async Task Un_403_de_Cloudflare_es_un_error_de_configuracion_del_cliente()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/riot/account/v1/*")).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(403).WithBody("error code: 1010"));

        var accion = () => Gateway().FindAccountAsync(Cuenta, default);

        (await accion.Should().ThrowAsync<RiotGatewayException>()).Which.Failure.Should().Be(RiotFailure.ClientMisconfigured);
    }

    [Fact]
    public async Task Ante_un_429_espera_el_Retry_After_y_reintenta()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .InScenario("429").WillSetStateTo("libre")
            .RespondWith(Response.Create().WithStatusCode(429).WithHeader("Retry-After", "1"));
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .InScenario("429").WhenStateIs("libre")
            .RespondWith(RiotFalso.Ok("{}"));
        var reloj = Stopwatch.StartNew();

        var json = await Gateway().GetMatchJsonAsync(new MatchId("LA2_1"), default);

        json.Should().Be("{}");
        reloj.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
        _riot.Servidor.LogEntries.Should().HaveCount(2);
    }

    [Fact]
    public async Task Si_el_429_persiste_Riot_queda_como_no_disponible()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(429).WithHeader("Retry-After", "0"));

        var accion = () => Gateway(("Riot:MaxRateLimitedRetries", "2")).GetMatchJsonAsync(new MatchId("LA2_1"), default);

        (await accion.Should().ThrowAsync<RiotGatewayException>()).Which.Failure.Should().Be(RiotFailure.Unavailable);
        _riot.Servidor.LogEntries.Should().HaveCount(3);
    }

    [Fact]
    public async Task Reintenta_los_5xx_con_espera_exponencial()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .InScenario("5xx").WillSetStateTo("recuperado")
            .RespondWith(Response.Create().WithStatusCode(503));
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .InScenario("5xx").WhenStateIs("recuperado")
            .RespondWith(RiotFalso.Ok("{}"));

        (await Gateway().GetMatchJsonAsync(new MatchId("LA2_1"), default)).Should().Be("{}");
    }

    [Fact]
    public async Task Despues_de_tres_reintentos_de_5xx_Riot_queda_como_no_disponible()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(500));

        var accion = () => Gateway().GetMatchJsonAsync(new MatchId("LA2_1"), default);

        (await accion.Should().ThrowAsync<RiotGatewayException>()).Which.Failure.Should().Be(RiotFailure.Unavailable);
        _riot.Servidor.LogEntries.Should().HaveCount(4, "un intento más los 3 reintentos de §10.1");
    }

    [Fact]
    public async Task Respeta_la_ventana_corta_del_rate_limit()
    {
        _riot.Servidor.Given(Request.Create().WithPath(new WildcardMatcher("/lol/match/v5/matches/*")).UsingGet())
            .RespondWith(RiotFalso.Ok("{}"));
        var gateway = Gateway(("Riot:ShortWindowLimit", "2"));
        var reloj = Stopwatch.StartNew();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(i => gateway.GetMatchJsonAsync(new MatchId($"LA2_{i}"), default)));

        reloj.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900), "con 2 por segundo, 5 pedidos ocupan al menos 3 ventanas");
    }

    public void Dispose()
    {
        _proveedores.ForEach(p => p.Dispose());
        _riot.Dispose();
    }
}
