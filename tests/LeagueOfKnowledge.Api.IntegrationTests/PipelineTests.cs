using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Api.Middleware;

namespace LeagueOfKnowledge.Api.IntegrationTests;

public class PipelineTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string ProblemJson = "application/problem+json";

    [Fact]
    public async Task Ruta_inexistente_devuelve_ProblemDetails_en_espanol_por_defecto()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/v1/no-existe");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        var problema = await LeerProblema(respuesta);
        problema.GetProperty("title").GetString().Should().Be("Recurso no encontrado");
        problema.GetProperty("status").GetInt32().Should().Be(404);
        problema.GetProperty("instance").GetString().Should().Be("/api/v1/no-existe");
        problema.TryGetProperty("traceId", out _).Should().BeTrue();
        problema.TryGetProperty("correlationId", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Los_errores_se_localizan_en_ingles_con_Accept_Language()
    {
        var cliente = factory.CreateClient();
        cliente.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");

        var respuesta = await cliente.GetAsync("/api/v1/no-existe");

        var problema = await LeerProblema(respuesta);
        problema.GetProperty("title").GetString().Should().Be("Resource not found");
    }

    [Fact]
    public async Task Error_de_validacion_devuelve_400_con_los_errores_por_campo()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/v1/pruebas/validacion");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        var problema = await LeerProblema(respuesta);
        problema.GetProperty("title").GetString().Should().Be("Solicitud inválida");
        problema.GetProperty("detail").GetString().Should().Be("Uno o más campos no son válidos.");
        problema.GetProperty("errors").GetProperty("GameName")[0].GetString().Should().Be("El nombre es obligatorio.");
    }

    [Fact]
    public async Task Error_inesperado_devuelve_500_sin_exponer_detalles_internos()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/v1/pruebas/error");

        respuesta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        cuerpo.Should().Contain("Error interno del servidor");
        cuerpo.Should().NotContain("Detalle interno").And.NotContain("InvalidOperationException");
    }

    [Fact]
    public async Task Las_rutas_estan_versionadas_bajo_api_v1()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/v1/pruebas/ok");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Headers.GetValues("api-supported-versions").Should().ContainSingle().Which.Should().StartWith("1");
    }

    [Fact]
    public async Task Version_no_soportada_no_llega_al_controller()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/v2/pruebas/ok");

        respuesta.IsSuccessStatusCode.Should().BeFalse();
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be(ProblemJson);
    }

    [Fact]
    public async Task Respeta_el_correlation_id_que_manda_el_cliente()
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        pedido.Headers.Add(CorrelationIdMiddleware.HeaderName, "demo-123");

        var respuesta = await factory.CreateClient().SendAsync(pedido);

        respuesta.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Should().Equal("demo-123");
    }

    [Fact]
    public async Task Genera_un_correlation_id_nuevo_si_el_del_cliente_no_es_valido()
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        pedido.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, "valor con espacios y <html>");

        var respuesta = await factory.CreateClient().SendAsync(pedido);

        var generado = respuesta.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        generado.Should().NotBeNullOrWhiteSpace().And.NotContain(" ");
    }

    [Fact]
    public async Task Publica_el_documento_OpenAPI_3_1_y_Swagger_UI()
    {
        var cliente = factory.CreateClient();

        var documento = await cliente.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var swagger = await cliente.GetAsync("/swagger/index.html");

        documento.GetProperty("openapi").GetString().Should().StartWith("3.1");
        documento.GetProperty("info").GetProperty("title").GetString().Should().Be("League of Knowledge API");
        swagger.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task El_documento_OpenAPI_incluye_los_comentarios_XML_de_los_controllers()
    {
        var documento = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var sync = documento.GetProperty("paths").GetProperty("/api/v1/accounts/{accountId}/sync").GetProperty("post");
        sync.GetProperty("summary").GetString().Should().Contain("Encola una sincronización");
        sync.GetProperty("responses").TryGetProperty("409", out _).Should().BeTrue();
    }

    [Theory]
    [InlineData("/api/v1/no-existe")]
    [InlineData("/health/live")]
    [InlineData("/openapi/v1.json")]
    public async Task Todas_las_respuestas_llevan_los_headers_de_seguridad(string ruta)
    {
        var respuesta = await factory.CreateClient().GetAsync(ruta);

        respuesta.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        respuesta.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        respuesta.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
    }

    private static async Task<JsonElement> LeerProblema(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>();
}
