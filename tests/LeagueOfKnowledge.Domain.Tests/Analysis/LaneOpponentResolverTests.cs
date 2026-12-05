using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class LaneOpponentResolverTests
{
    [Fact]
    public void Devuelve_al_participante_del_mismo_rol_del_equipo_contrario()
    {
        var partida = MatchBuilder.Nueva().ConCuenta(Role.Jungle).Build();
        var cuenta = partida.FindParticipant(MatchBuilder.CuentaHash)!;

        var rival = LaneOpponentResolver.Resolve(partida, cuenta);

        rival.Should().NotBeNull();
        rival!.Role.Should().Be(Role.Jungle);
        rival.Team.Should().NotBe(cuenta.Team);
    }

    [Fact]
    public void Sin_rol_no_hay_rival_de_linea()
    {
        var partida = MatchBuilder.Nueva().ConCuenta(Role.Mid, ajuste: p => p.ConRol(null)).Build();

        LaneOpponentResolver.Resolve(partida, partida.FindParticipant(MatchBuilder.CuentaHash)!).Should().BeNull();
    }

    [Fact]
    public void Si_el_rival_intercambio_el_rol_no_hay_rival_de_linea_unico()
    {
        // El mid rival figura como top: en rojo quedan dos tops y ningún mid.
        var partida = MatchBuilder.Nueva().ConCuenta(Role.Mid).ConRival(r => r.ConRol(Role.Top)).Build();

        LaneOpponentResolver.Resolve(partida, partida.FindParticipant(MatchBuilder.CuentaHash)!).Should().BeNull();
    }

    [Fact]
    public void Con_dos_rivales_del_mismo_rol_no_hay_rival_unico()
    {
        // El top rival (participante 6) figura como mid: en rojo quedan dos mids.
        var partida = MatchBuilder.Nueva().ConCuenta(Role.Mid).ConParticipante(6, p => p.ConRol(Role.Mid)).Build();

        LaneOpponentResolver.Resolve(partida, partida.FindParticipant(MatchBuilder.CuentaHash)!).Should().BeNull();
    }
}
