using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Tests.Accounts;

public class GetAccountTests
{
    private readonly IAccountRepository _cuentas = Substitute.For<IAccountRepository>();

    [Fact]
    public async Task Devuelve_la_cuenta_con_su_rango_actual_por_cola()
    {
        var cuenta = Escenario.Cuenta();
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Gold, Division.II, 40, 10, 8, Escenario.Ahora.AddDays(-2)));
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Gold, Division.I, 5, 12, 8, Escenario.Ahora));
        _cuentas.GetAsync(cuenta.Id, Arg.Any<CancellationToken>()).Returns(cuenta);

        var dto = await new GetAccountHandler(_cuentas).Handle(new GetAccountQuery(cuenta.Id), CancellationToken.None);

        dto.Id.Should().Be(cuenta.Id);
        dto.RiotId.Should().Be("DON IBARRA#TAXI");
        dto.CurrentRanks.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Queue = Queue.Flex, Tier = Tier.Gold, Division = (Division?)Division.I, LeaguePoints = 5,
        });
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound()
    {
        var accion = () => new GetAccountHandler(_cuentas).Handle(new GetAccountQuery(Guid.NewGuid()), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public void El_dto_no_expone_el_PUUID()
    {
        typeof(AccountDto).GetProperties().Should().NotContain(p => p.PropertyType == typeof(Puuid) || p.Name.Contains("Puuid"));
    }
}
