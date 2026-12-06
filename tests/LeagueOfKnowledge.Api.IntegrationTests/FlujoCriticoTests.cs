using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Api.IntegrationTests.Persistencia;
using LeagueOfKnowledge.Api.Security;
using LeagueOfKnowledge.Domain.Sync;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

namespace LeagueOfKnowledge.Api.IntegrationTests;

/// <summary>
/// Vertical slice de punta a punta (v0.2-slice): registrar → sincronizar en segundo plano → analizar,
/// con la Api real, PostgreSQL real y las 8 partidas reales servidas por un Riot simulado.
/// </summary>
public sealed class FlujoCriticoTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string ProblemJson = "application/problem+json";
    private static readonly object Registro = new { riotId = $"{RiotFalso.GameName}#{RiotFalso.TagLine}", platform = "LA2" };

    private readonly RiotFalso _riot = new RiotFalso().ServirFixtures();
    private ApiCompletaFactory _api = null!;

    public async Task InitializeAsync() => _api = new ApiCompletaFactory(await BaseDeDatosDePrueba.CrearAsync(postgres), _riot);

    public async Task DisposeAsync()
    {
        await _api.DisposeAsync();
        _riot.Dispose();
    }

    [Fact]
    public async Task Registra_sincroniza_y_analiza_las_partidas_reales()
    {
        var cliente = _api.ClienteAdmin();

        var registro = await cliente.PostAsJsonAsync("/api/v1/accounts", Registro);
        registro.StatusCode.Should().Be(HttpStatusCode.Created);
        var cuenta = await Leer(registro);
        var cuentaId = cuenta.GetProperty("id").GetGuid();
        registro.Headers.Location!.AbsolutePath.Should().Be($"/api/v1/accounts/{cuentaId}");
        cuenta.GetProperty("riotId").GetString().Should().Be("DON IBARRA#TAXI");
        cuenta.TryGetProperty("puuid", out _).Should().BeFalse("OWASP API3: el PUUID no sale de la Api");

        var sync = await cliente.PostAsync($"/api/v1/accounts/{cuentaId}/sync", null);
        sync.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var jobId = (await Leer(sync)).GetProperty("syncJobId").GetGuid();
        sync.Headers.Location!.AbsolutePath.Should().Be($"/api/v1/accounts/{cuentaId}/sync/{jobId}");

        var estado = await EsperarFin(cliente, sync.Headers.Location);
        estado.GetProperty("status").GetString().Should().Be("Completed");
        (estado.GetProperty("discovered").GetInt32(), estado.GetProperty("downloaded").GetInt32(), estado.GetProperty("failed").GetInt32())
            .Should().Be((8, 8, 0));

        var resumen = await cliente.GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{cuentaId}/summary");
        (resumen.GetProperty("games").GetInt32(), resumen.GetProperty("wins").GetInt32(), resumen.GetProperty("losses").GetInt32())
            .Should().Be((7, 5, 2));
        resumen.GetProperty("netWins").GetInt32().Should().Be(3);
        resumen.GetProperty("remakesExcluded").GetInt32().Should().Be(1);
        resumen.GetProperty("currentRanks").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("tier").GetString().Should().Be("Emerald");

        var mid = await cliente.GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{cuentaId}/roles/mid/report");
        var stats = mid.GetProperty("stats");
        (stats.GetProperty("games").GetInt32(), stats.GetProperty("wins").GetInt32(), stats.GetProperty("netWins").GetInt32())
            .Should().Be((3, 2, 1));

        var curva = await cliente.GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{cuentaId}/net-wins?granularity=match");
        curva.GetProperty("total").GetInt32().Should().Be(3);
        var puntos = curva.GetProperty("points").EnumerateArray().ToList();
        puntos.Should().HaveCount(7).And.NotContain(p => p.GetProperty("matchId").GetString() == "LA2_9000000002", "es el remake");
        puntos[^1].GetProperty("cumulative").GetInt32().Should().Be(3);
        curva.GetProperty("weekly").GetArrayLength().Should().Be(0);

        var soloQ = await cliente.GetFromJsonAsync<JsonElement>($"/api/v1/accounts/{cuentaId}/summary?queue=solo");
        (soloQ.GetProperty("games").GetInt32(), soloQ.GetProperty("netWins").GetInt32()).Should().Be((1, -1));
    }

    [Fact]
    public async Task La_sincronizacion_incremental_pide_solo_lo_posterior_a_la_ultima_partida_guardada()
    {
        var cliente = _api.ClienteAdmin();
        var cuentaId = (await Leer(await cliente.PostAsJsonAsync("/api/v1/accounts", Registro))).GetProperty("id").GetGuid();
        var inicial = await cliente.PostAsync($"/api/v1/accounts/{cuentaId}/sync?mode=initial", null);
        await EsperarFin(cliente, inicial.Headers.Location!);
        var ultima = RiotFixtures.CargarTodas().Max(m => m.StartedAt);
        _riot.Servidor.ResetLogEntries();

        var incremental = await cliente.PostAsync($"/api/v1/accounts/{cuentaId}/sync?mode=incremental", null);
        incremental.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var estado = await EsperarFin(cliente, incremental.Headers.Location!);

        estado.GetProperty("mode").GetString().Should().Be("Incremental");
        estado.GetProperty("status").GetString().Should().Be("Completed");
        estado.GetProperty("downloaded").GetInt32().Should().Be(0, "las 8 partidas ya estaban guardadas");
        var pedidosDeIds = _riot.Servidor.LogEntries
            .Where(e => e.RequestMessage!.Path.EndsWith("/ids", StringComparison.Ordinal))
            .Select(e => e.RequestMessage!.Query!["startTime"].Single())
            .ToList();
        pedidosDeIds.Should().HaveCount(2, "una página por cola ranked")
            .And.OnlyContain(inicio => inicio == ultima.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Registrar_dos_veces_la_misma_cuenta_devuelve_la_existente()
    {
        var cliente = _api.ClienteAdmin();
        var primera = await Leer(await cliente.PostAsJsonAsync("/api/v1/accounts", Registro));

        var segunda = await cliente.PostAsJsonAsync("/api/v1/accounts", Registro);

        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Leer(segunda)).GetProperty("id").GetGuid().Should().Be(primera.GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("/api/v1/accounts")]
    [InlineData("/api/v1/accounts/00000000-0000-0000-0000-000000000001/sync")]
    [InlineData("/api/v1/champions/sync")]
    public async Task Sin_X_Admin_Key_los_comandos_devuelven_401(string ruta)
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync(ruta, Registro);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        (await Leer(respuesta)).GetProperty("detail").GetString().Should().Contain("X-Admin-Key");
    }

    [Theory]
    [InlineData("/api/v1/accounts")]
    [InlineData("/api/v1/accounts/00000000-0000-0000-0000-000000000001/sync")]
    [InlineData("/api/v1/champions/sync")]
    public async Task Con_una_X_Admin_Key_invalida_los_comandos_devuelven_403(string ruta)
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add(AdminKeyAuthenticationHandler.HeaderName, "otra-clave");

        var respuesta = await cliente.PostAsJsonAsync(ruta, Registro);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
    }

    [Fact]
    public async Task Las_consultas_no_requieren_clave_y_una_cuenta_inexistente_es_404()
    {
        var respuesta = await _api.CreateClient().GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/summary");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        (await Leer(respuesta)).GetProperty("detail").GetString().Should().Be("El recurso pedido no existe.");
    }

    [Fact]
    public async Task Un_segundo_sync_con_uno_activo_devuelve_409_con_el_job_en_curso()
    {
        var cliente = _api.ClienteAdmin();
        var cuentaId = (await Leer(await cliente.PostAsJsonAsync("/api/v1/accounts", Registro))).GetProperty("id").GetGuid();

        // Un job activo que el worker no conoce (se crea después del arranque), así no termina durante el test.
        var activo = SyncJob.Create(cuentaId, SyncMode.Initial, DateTimeOffset.UtcNow);
        await using (var contexto = _api.BaseDeDatos.NuevoContexto())
        {
            new SyncJobRepository(contexto).Add(activo);
            await contexto.SaveChangesAsync();
        }

        var respuesta = await cliente.PostAsync($"/api/v1/accounts/{cuentaId}/sync", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Leer(respuesta)).GetProperty("activeSyncJobId").GetGuid().Should().Be(activo.Id);
    }

    [Fact]
    public async Task Un_Riot_ID_invalido_devuelve_400_con_los_errores()
    {
        var respuesta = await _api.ClienteAdmin().PostAsJsonAsync("/api/v1/accounts", new { riotId = "sin-tag", platform = "LA2" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Leer(respuesta)).GetProperty("errors").EnumerateObject().Should().NotBeEmpty();
    }

    [Fact]
    public async Task Una_plataforma_fuera_del_enum_devuelve_400()
    {
        var respuesta = await _api.ClienteAdmin().PostAsJsonAsync("/api/v1/accounts", new { riotId = "DON IBARRA#TAXI", platform = "evil.example.com" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
    }

    [Fact]
    public async Task Una_clave_de_Riot_vencida_al_registrar_devuelve_502_sin_detalles_internos()
    {
        _riot.Servidor.Reset();
        _riot.Json("/riot/account/v1/*", new { status = new { message = "Forbidden", status_code = 403 } }, status: 403);

        var respuesta = await _api.ClienteAdmin().PostAsJsonAsync("/api/v1/accounts", Registro);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        var problema = await Leer(respuesta);
        problema.GetProperty("detail").GetString().Should().Be("La clave de Riot es inválida o está vencida.");
        (await respuesta.Content.ReadAsStringAsync()).Should().NotContain(RiotFalso.Clave);
    }

    private static async Task<JsonElement> EsperarFin(HttpClient cliente, Uri estado)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var actual = await cliente.GetFromJsonAsync<JsonElement>(estado);
            if (actual.GetProperty("status").GetString() is "Completed" or "Failed" || DateTime.UtcNow > limite)
            {
                return actual;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }
    }

    private static async Task<JsonElement> Leer(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>();
}
