using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Api.IntegrationTests.Persistencia;
using LeagueOfKnowledge.Application.Ask;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure.Ai;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace LeagueOfKnowledge.Api.IntegrationTests;

/// <summary>RF-09 a RF-11, RF-13 y RF-14 contra la Api real y PostgreSQL, con las 8 partidas reales ya guardadas y un LLM simulado.</summary>
public sealed class PreguntasYPuntosDeQuiebreTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string ProblemJson = "application/problem+json";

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

    private HttpClient Cliente(IChatClient? llm = null, IReadOnlyDictionary<string, string>? ajustes = null)
    {
        var api = new ApiCompletaFactory(
            _bd,
            _riot,
            llm is null ? null : servicios => servicios.AddSingleton(llm),
            ajustes);
        _apis.Add(api);
        return api.CreateClient();
    }

    private Task<HttpResponseMessage> Preguntar(HttpClient cliente, string pregunta, Guid? cuenta = null) =>
        cliente.PostAsJsonAsync($"/api/v1/accounts/{cuenta ?? _cuentaId}/ask", new { question = pregunta });

    [Fact]
    public async Task Los_puntos_de_quiebre_piden_al_menos_60_partidas()
    {
        var resultado = await Cliente().GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{_cuentaId}/break-points");

        (resultado.GetProperty("games").GetInt32(), resultado.GetProperty("minimumGames").GetInt32()).Should().Be((7, 60));
        resultado.GetProperty("points").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task El_reporte_del_rol_incluye_los_factores_de_victoria()
    {
        var reporte = await Cliente().GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{_cuentaId}/roles/mid/report");

        var factores = reporte.GetProperty("winFactors");
        factores.GetProperty("isSampleSufficient").GetBoolean().Should().BeFalse("hay 3 partidas en mid");
        factores.GetProperty("explanation").GetString().Should().Contain("hacen falta al menos 8");
    }

    [Fact]
    public async Task Expone_el_pool_de_campeones_del_rol()
    {
        var pool = await Cliente().GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{_cuentaId}/roles/mid/champions");

        pool.GetProperty("role").GetString().Should().Be("Mid");
        pool.GetProperty("requiredGames").GetInt32().Should().Be(10);
        var campeones = pool.GetProperty("champions").EnumerateArray().ToList();
        campeones.Sum(c => c.GetProperty("games").GetInt32()).Should().Be(3);
        campeones.Should().OnlyContain(c => c.GetProperty("tier").GetString() == "SinEvidencia");
    }

    [Fact]
    public async Task Expone_los_matchups_del_rol_por_clase_del_rival()
    {
        var matchups = await Cliente().GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{_cuentaId}/roles/mid/matchups");

        matchups.GetProperty("role").GetString().Should().Be("Mid");
        (matchups.GetProperty("byOpponentClass").EnumerateArray().Sum(c => c.GetProperty("games").GetInt32())
            + matchups.GetProperty("gamesWithoutOpponentClass").GetInt32()).Should().Be(3);
    }

    [Theory]
    [InlineData("champions")]
    [InlineData("matchups")]
    public async Task Un_rol_invalido_devuelve_400(string recurso)
    {
        var respuesta = await Cliente().GetAsync($"/api/v1/accounts/{_cuentaId}/roles/adc/{recurso}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
    }

    [Fact]
    public async Task Las_herramientas_de_pool_campeon_y_matchups_se_ejecutan_con_la_cuenta_fijada()
    {
        var llm = new ChatClientGuionado((_, vuelta) => vuelta == 1
            ? ChatClientGuionado.Llamar(
                (AskTools.ChampionPool, new() { ["role"] = "Mid" }),
                (AskTools.ChampionStats, new() { ["championName"] = "Brand" }),
                (AskTools.Matchups, new() { ["role"] = "Support" }))
            : ChatClientGuionado.Texto("Con 3 partidas en mid todavía no hay evidencia."));

        var cuerpo = await (await Preguntar(Cliente(llm), "¿Qué campeones me convienen?")).Content.ReadFromJsonAsync<JsonElement>();

        cuerpo.GetProperty("toolsUsed").EnumerateArray().Select(t => t.GetString())
            .Should().Equal(AskTools.ChampionPool, AskTools.ChampionStats, AskTools.Matchups);
        cuerpo.GetProperty("basedOn").GetString().Should().Be("basado en: pool de campeones, estadísticas de un campeón, matchups por clase");
        var resultados = llm.Pedidos[1].Mensajes.SelectMany(m => m.Contents).OfType<FunctionResultContent>()
            .Select(r => JsonSerializer.Serialize(r.Result)).ToList();
        resultados[0].Should().Contain("\"role\":\"Mid\"");
        resultados[2].Should().Contain("\"role\":\"Support\"");
    }

    [Fact]
    public async Task Responde_con_datos_de_las_herramientas_y_deja_la_trazabilidad()
    {
        var llm = new ChatClientGuionado((mensajes, vuelta) => vuelta == 1
            ? ChatClientGuionado.Llamar((AskTools.AccountSummary, new() { ["queue"] = "Flex" }))
            : ChatClientGuionado.Texto("En 6 partidas de flex tenés +4 victorias netas."));

        var respuesta = await Preguntar(Cliente(llm), "¿Cómo me va?");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("answer").GetString().Should().Be("En 6 partidas de flex tenés +4 victorias netas.");
        cuerpo.GetProperty("toolsUsed").EnumerateArray().Select(t => t.GetString()).Should().Equal(AskTools.AccountSummary);
        cuerpo.GetProperty("basedOn").GetString().Should().Be("basado en: resumen de la cuenta");

        var resultadoDeLaHerramienta = llm.Pedidos[1].Mensajes.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        JsonSerializer.Serialize(resultadoDeLaHerramienta.Result).Should()
            .Contain("\"games\":6", "el modelo pidió solo flex: 6 de las 7 partidas válidas").And.Contain("\"netWins\":4");

        await using var contexto = _bd.NuevoContexto();
        var log = await contexto.AskLogs.SingleAsync();
        (log.AccountId, log.Question).Should().Be((_cuentaId, "¿Cómo me va?"));
        log.ToolsUsed.Should().Equal(AskTools.AccountSummary);
    }

    [Fact]
    public async Task El_modelo_no_recibe_ni_puede_elegir_la_cuenta()
    {
        var llm = new ChatClientGuionado((_, _) => ChatClientGuionado.Texto("Hola."));

        await Preguntar(Cliente(llm), "¿Cómo me va?");

        var (mensajes, opciones) = llm.Pedidos.Single();
        opciones!.Tools!.Select(t => t.Name).Should().BeEquivalentTo(
            [AskTools.AccountSummary, AskTools.RoleReport, AskTools.ChampionPool, AskTools.ChampionStats, AskTools.Matchups,
                AskTools.NetWins, AskTools.BreakPoints]);
        opciones.Tools!.OfType<AIFunction>().Select(f => f.JsonSchema.ToString())
            .Should().OnlyContain(esquema => !esquema.Contains("account", StringComparison.OrdinalIgnoreCase));
        string.Concat(mensajes.Select(m => m.Text)).Should().NotContain(_cuentaId.ToString());
        mensajes[0].Role.Should().Be(ChatRole.System);
        mensajes[^1].Text.Should().Be("¿Cómo me va?");
    }

    [Fact]
    public async Task Ejecuta_como_maximo_cinco_herramientas_por_pregunta()
    {
        var llm = new ChatClientGuionado((_, _) => ChatClientGuionado.Llamar(
            (AskTools.BreakPoints, new()), (AskTools.BreakPoints, new()), (AskTools.BreakPoints, new())));

        var respuesta = await Preguntar(Cliente(llm), "Analizá todo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("answer").GetString().Should().Be(AskAssistant.EmptyAnswer);
        cuerpo.GetProperty("toolsUsed").EnumerateArray().Select(t => t.GetString()).Should().Equal(AskTools.BreakPoints);

        var resultados = llm.Pedidos[^1].Mensajes.SelectMany(m => m.Contents).OfType<FunctionResultContent>().ToList();
        resultados.Count(r => !EsAvisoDeLimite(r)).Should().Be(5);
        resultados.Should().Contain(r => EsAvisoDeLimite(r));
    }

    private static bool EsAvisoDeLimite(FunctionResultContent resultado) =>
        JsonSerializer.Serialize(resultado.Result) == JsonSerializer.Serialize(AskAssistant.ToolLimitReached);

    [Fact]
    public async Task Una_herramienta_que_no_existe_no_figura_en_la_trazabilidad()
    {
        var llm = new ChatClientGuionado((_, vuelta) => vuelta == 1
            ? ChatClientGuionado.Llamar(("get_rival_history", new() { ["rival"] = "Faker" }))
            : ChatClientGuionado.Texto("No tengo ese dato."));

        var cuerpo = await (await Preguntar(Cliente(llm), "¿Cómo me va contra Faker?")).Content.ReadFromJsonAsync<JsonElement>();

        cuerpo.GetProperty("toolsUsed").GetArrayLength().Should().Be(0);
        cuerpo.GetProperty("basedOn").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Una_pregunta_de_mas_de_500_caracteres_devuelve_400()
    {
        var respuesta = await Preguntar(Cliente(new ChatClientGuionado((_, _) => ChatClientGuionado.Texto("x"))), new string('a', 501));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("Question", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Pasado_el_limite_de_preguntas_por_minuto_devuelve_429()
    {
        var cliente = Cliente(
            new ChatClientGuionado((_, _) => ChatClientGuionado.Texto("ok")),
            new Dictionary<string, string> { ["RateLimiting:AskPermitLimitPerMinute"] = "2" });

        var estados = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            estados.Add((await Preguntar(cliente, "¿Cómo me va?")).StatusCode);
        }

        estados.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests);
        (await cliente.GetAsync($"/api/v1/accounts/{_cuentaId}")).StatusCode.Should().Be(HttpStatusCode.OK, "el límite de /ask no frena al resto");
    }

    [Fact]
    public async Task Sin_proveedor_de_IA_devuelve_503_y_el_resto_de_la_api_sigue_funcionando()
    {
        var cliente = Cliente();

        var respuesta = await Preguntar(cliente, "¿Cómo me va?");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()
            .Should().Contain("El resto del análisis sigue funcionando");
        (await cliente.GetAsync($"/api/v1/accounts/{_cuentaId}/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Si_el_proveedor_falla_devuelve_503_sin_detalles_internos()
    {
        var llm = new ChatClientGuionado((_, _) => throw new HttpRequestException("500 de Gemini con detalle interno"));

        var respuesta = await Preguntar(Cliente(llm), "¿Cómo me va?");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await respuesta.Content.ReadAsStringAsync()).Should().NotContain("detalle interno");
    }

    [Fact]
    public async Task Preguntar_por_una_cuenta_inexistente_devuelve_404()
    {
        var respuesta = await Preguntar(Cliente(new ChatClientGuionado((_, _) => ChatClientGuionado.Texto("x"))), "Hola", Guid.NewGuid());

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
