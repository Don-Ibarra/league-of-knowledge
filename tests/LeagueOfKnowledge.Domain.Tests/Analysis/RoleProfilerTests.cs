using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class RoleProfilerTests
{
    private static IEnumerable<AccountMatch> Partidas(Role rol, int cantidad, DateTimeOffset? desde = null) =>
        Enumerable.Range(0, cantidad).Select(i => AccountMatch.Of(
            MatchBuilder.Nueva().ConCuenta(rol).Empezada((desde ?? MatchBuilder.FechaBase).AddHours(i)).Build(),
            MatchBuilder.CuentaHash)!);

    [Fact]
    public void El_rol_principal_es_el_de_mas_partidas_y_los_demas_son_secundarios_por_cantidad()
    {
        var partidas = Partidas(Role.Jungle, 5).Concat(Partidas(Role.Mid, 2)).Concat(Partidas(Role.Support, 3));

        var perfil = RoleProfiler.Profile(partidas);

        perfil.Principal.Should().Be(Role.Jungle);
        perfil.Secondary.Should().Equal(Role.Support, Role.Mid);
        perfil.GamesByRole[Role.Jungle].Should().Be(5);
    }

    [Fact]
    public void Ignora_remakes_y_partidas_sin_rol()
    {
        var remakes = Enumerable.Range(0, 5).Select(_ => AccountMatch.Of(
            MatchBuilder.Nueva().ConCuenta(Role.Top).Remake().Build(), MatchBuilder.CuentaHash)!);
        var sinRol = Enumerable.Range(0, 5).Select(_ => AccountMatch.Of(
            MatchBuilder.Nueva().ConCuenta(Role.Top, ajuste: p => p.ConRol(null)).Build(), MatchBuilder.CuentaHash)!);

        var perfil = RoleProfiler.Profile(remakes.Concat(sinRol).Concat(Partidas(Role.Mid, 1)));

        perfil.Principal.Should().Be(Role.Mid);
        perfil.Secondary.Should().BeEmpty();
    }

    [Fact]
    public void Ante_un_empate_gana_el_rol_jugado_mas_recientemente()
    {
        var viejas = Partidas(Role.Top, 3, MatchBuilder.FechaBase);
        var nuevas = Partidas(Role.Support, 3, MatchBuilder.FechaBase.AddDays(10));

        RoleProfiler.Profile(viejas.Concat(nuevas)).Principal.Should().Be(Role.Support);
    }

    [Fact]
    public void Sin_partidas_validas_no_hay_rol_principal()
    {
        var perfil = RoleProfiler.Profile([]);

        perfil.Principal.Should().BeNull();
        perfil.Secondary.Should().BeEmpty();
        perfil.KindOf(Role.Mid).Should().BeNull();
    }

    [Fact]
    public void Indica_si_un_rol_es_principal_o_secundario()
    {
        var perfil = RoleProfiler.Profile(Partidas(Role.Jungle, 2).Concat(Partidas(Role.Mid, 1)));

        perfil.KindOf(Role.Jungle).Should().Be(RoleKind.Principal);
        perfil.KindOf(Role.Mid).Should().Be(RoleKind.Secundario);
        perfil.KindOf(Role.Top).Should().BeNull();
    }
}
