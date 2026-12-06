using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;

namespace LeagueOfKnowledge.Application.Tests.Accounts;

public class RegisterAccountTests
{
    private readonly IRiotGateway _riot = Substitute.For<IRiotGateway>();
    private readonly IAccountRepository _cuentas = Substitute.For<IAccountRepository>();
    private readonly IUnitOfWork _unidad = Substitute.For<IUnitOfWork>();

    private RegisterAccountHandler Handler() => new(_riot, _cuentas, _unidad, Escenario.Reloj());

    private void RiotDevuelveLaCuenta() =>
        _riot.FindAccountAsync(Arg.Any<RiotId>(), Arg.Any<CancellationToken>())
            .Returns(new RiotAccount(Escenario.PuuidCuenta, Escenario.RiotIdCuenta));

    [Fact]
    public async Task Registra_una_cuenta_nueva_con_el_PUUID_de_Riot()
    {
        RiotDevuelveLaCuenta();

        var resultado = await Handler().Handle(new RegisterAccountCommand("don ibarra#taxi", Platform.LA2), CancellationToken.None);

        resultado.Created.Should().BeTrue();
        resultado.Account.RiotId.Should().Be("DON IBARRA#TAXI", "se guarda el Riot ID canónico que devuelve Riot");
        resultado.Account.Platform.Should().Be(Platform.LA2);
        resultado.Account.RegisteredAt.Should().Be(Escenario.Ahora);
        _cuentas.Received(1).Add(Arg.Is<TrackedAccount>(c => c.Puuid == Escenario.PuuidCuenta));
        await _unidad.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Es_idempotente_si_la_cuenta_ya_existe()
    {
        RiotDevuelveLaCuenta();
        var existente = Escenario.Cuenta();
        _cuentas.FindByPuuidAsync(Escenario.PuuidCuenta, Arg.Any<CancellationToken>()).Returns(existente);

        var resultado = await Handler().Handle(new RegisterAccountCommand("DON IBARRA#TAXI", Platform.LA2), CancellationToken.None);

        resultado.Created.Should().BeFalse();
        resultado.Account.Id.Should().Be(existente.Id);
        _cuentas.DidNotReceive().Add(Arg.Any<TrackedAccount>());
        await _unidad.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Una_cuenta_que_no_existe_en_Riot_es_NotFound()
    {
        _riot.FindAccountAsync(Arg.Any<RiotId>(), Arg.Any<CancellationToken>()).Returns((RiotAccount?)null);

        var accion = () => Handler().Handle(new RegisterAccountCommand("Nadie#0000", Platform.LA2), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
        _cuentas.DidNotReceive().Add(Arg.Any<TrackedAccount>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("SinTag")]
    [InlineData("ab#TAG")]
    [InlineData("Nombre#TAGLARGO")]
    [InlineData("#TAG")]
    [InlineData("Nombre#")]
    [InlineData(" Nombre#TAG")]
    public void El_validador_rechaza_riot_ids_invalidos(string riotId)
    {
        var resultado = new RegisterAccountValidator().Validate(new RegisterAccountCommand(riotId, Platform.LA2));

        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(RegisterAccountCommand.RiotId));
    }

    [Fact]
    public void El_validador_acepta_nombres_con_espacios()
    {
        new RegisterAccountValidator().Validate(new RegisterAccountCommand("DON IBARRA#TAXI", Platform.LA2)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void El_validador_solo_acepta_plataformas_del_enum_cerrado()
    {
        var resultado = new RegisterAccountValidator().Validate(new RegisterAccountCommand("DON IBARRA#TAXI", (Platform)99));

        resultado.Errors.Should().ContainSingle(e => e.PropertyName == nameof(RegisterAccountCommand.Platform));
    }
}
