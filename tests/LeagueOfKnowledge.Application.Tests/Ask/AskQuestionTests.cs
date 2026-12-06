using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Ask;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;
using NSubstitute.ExceptionExtensions;

namespace LeagueOfKnowledge.Application.Tests.Ask;

public class AskQuestionTests
{
    private readonly IAccountRepository _cuentas = Substitute.For<IAccountRepository>();
    private readonly IAskAssistant _asistente = Substitute.For<IAskAssistant>();
    private readonly IAskLogRepository _logs = Substitute.For<IAskLogRepository>();
    private readonly IUnitOfWork _unidad = Substitute.For<IUnitOfWork>();
    private readonly TrackedAccount _cuenta = Escenario.Cuenta();

    public AskQuestionTests() => _cuentas.GetAsync(_cuenta.Id, Arg.Any<CancellationToken>()).Returns(_cuenta);

    private Task<AskQuestionResult> Preguntar(string pregunta, Guid? cuenta = null) =>
        new AskQuestionHandler(_cuentas, _asistente, _logs, _unidad, Escenario.Reloj())
            .Handle(new AskQuestionCommand(cuenta ?? _cuenta.Id, pregunta), CancellationToken.None);

    [Fact]
    public async Task Delega_en_el_asistente_con_la_cuenta_fijada_por_el_servidor_y_devuelve_la_trazabilidad()
    {
        _asistente.AskAsync(_cuenta.Id, "¿Cómo me va en flex?", Arg.Any<CancellationToken>())
            .Returns(new AskAnswer("En 87 partidas de flex tenés +13.", [AskTools.AccountSummary, AskTools.RoleReport, AskTools.AccountSummary]));

        var resultado = await Preguntar("  ¿Cómo me va en flex?  ");

        resultado.Answer.Should().Be("En 87 partidas de flex tenés +13.");
        resultado.ToolsUsed.Should().Equal(AskTools.AccountSummary, AskTools.RoleReport);
        resultado.BasedOn.Should().Be("basado en: resumen de la cuenta, reporte por rol");
    }

    [Fact]
    public async Task Registra_la_auditoria_en_ask_logs()
    {
        _asistente.AskAsync(default, default!, default).ReturnsForAnyArgs(new AskAnswer("Respuesta", [AskTools.NetWins]));

        await Preguntar("¿Cómo viene mi curva?");

        _logs.Received(1).Add(Arg.Is<AskLogEntry>(l =>
            l.AccountId == _cuenta.Id && l.Question == "¿Cómo viene mi curva?" && l.ToolsUsed.SequenceEqual(new[] { AskTools.NetWins })
            && l.LatencyMs >= 0 && l.CreatedAt == Escenario.Ahora));
        await _unidad.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ignora_herramientas_que_no_existen_y_sin_herramientas_no_arma_basado_en()
    {
        _asistente.AskAsync(default, default!, default).ReturnsForAnyArgs(new AskAnswer("No tengo ese dato.", ["get_rival_history"]));

        var resultado = await Preguntar("¿Cómo me va contra Faker?");

        resultado.ToolsUsed.Should().BeEmpty();
        resultado.BasedOn.Should().BeNull();
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound_y_no_llama_al_asistente()
    {
        var accion = () => Preguntar("Hola", Guid.NewGuid());

        await accion.Should().ThrowAsync<NotFoundException>();
        await _asistente.DidNotReceiveWithAnyArgs().AskAsync(default, default!, default);
    }

    [Fact]
    public async Task Si_el_proveedor_no_esta_disponible_no_registra_nada()
    {
        _asistente.AskAsync(default, default!, default).ThrowsAsyncForAnyArgs(new AssistantUnavailableException("sin clave"));

        var accion = () => Preguntar("Hola");

        await accion.Should().ThrowAsync<AssistantUnavailableException>();
        _logs.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void El_validador_rechaza_preguntas_vacias(string pregunta)
    {
        new AskQuestionValidator().Validate(new AskQuestionCommand(Guid.NewGuid(), pregunta)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void El_validador_acepta_500_caracteres_y_rechaza_501()
    {
        var validador = new AskQuestionValidator();

        validador.Validate(new AskQuestionCommand(Guid.NewGuid(), new string('a', 500))).IsValid.Should().BeTrue();
        validador.Validate(new AskQuestionCommand(Guid.NewGuid(), new string('a', 501))).Errors
            .Should().ContainSingle().Which.PropertyName.Should().Be("Question");
    }
}
