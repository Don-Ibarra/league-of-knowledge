using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Fixtures;

namespace LeagueOfKnowledge.Domain.Tests.Matches;

/// <summary>Las 8 partidas reales anonimizadas de LA2 cumplen las invariantes del dominio.</summary>
public class FixturesRealesTests
{
    public static TheoryData<string> Partidas() => new(RiotFixtures.Esperados().Select(e => e.MatchId));

    [Fact]
    public void Se_cargan_las_8_partidas_reales()
    {
        RiotFixtures.CargarTodas().Should().HaveCount(8);
    }

    [Theory]
    [MemberData(nameof(Partidas))]
    public void Cada_partida_real_respeta_el_manifiesto(string matchId)
    {
        var esperado = RiotFixtures.Esperados().Single(e => e.MatchId == matchId);

        var partida = RiotFixtures.Cargar(matchId);
        var cuenta = partida.FindParticipant(RiotFixtures.CuentaHash);

        partida.Participants.Should().HaveCount(10);
        ((int)partida.Queue).Should().Be(esperado.QueueId);
        partida.Patch.ToString().Should().Be(esperado.Parche);
        partida.IsRemake.Should().Be(esperado.EsRemake);
        cuenta.Should().NotBeNull();
        cuenta!.Role.Should().Be(Roles.FromTeamPosition(esperado.TeamPosition));
        cuenta.Win.Should().Be(esperado.Gano);
    }

    [Fact]
    public void El_remake_real_se_detecta_y_tiene_participantes_sin_rol()
    {
        var remake = RiotFixtures.Cargar("LA2_9000000002");

        remake.IsRemake.Should().BeTrue();
        remake.Duration.Should().BeLessThan(TimeSpan.FromMinutes(5));
        remake.Participants.Should().Contain(p => p.Role == null);
    }

    [Fact]
    public void En_las_partidas_validas_todos_tienen_rol_y_rival_de_linea_unico()
    {
        foreach (var partida in RiotFixtures.CargarTodas().Where(p => !p.IsRemake))
        {
            partida.Participants.Should().OnlyContain(p => p.Role != null, $"S-03: {partida.Id}");
            foreach (var equipo in partida.Participants.GroupBy(p => p.Team))
            {
                equipo.Select(p => p.Role).Should().OnlyHaveUniqueItems();
            }
        }
    }

    [Fact]
    public void La_partida_mas_vieja_del_anio_es_del_parche_anterior()
    {
        var partidas = RiotFixtures.CargarTodas();

        var masVieja = partidas.MinBy(p => p.StartedAt)!;

        masVieja.Patch.ToString().Should().Be("15.24");
        partidas.Should().OnlyContain(p => p.Patch >= masVieja.Patch);
    }

    [Fact]
    public void Las_partidas_validas_tienen_estadisticas_al_minuto_10_y_15()
    {
        foreach (var partida in RiotFixtures.CargarTodas().Where(p => !p.IsRemake))
        {
            partida.HasTimeline.Should().BeTrue();
            partida.Participants.Should().OnlyContain(p =>
                p.Timeline != null && p.Timeline.GoldAt15 > p.Timeline.GoldAt10 && p.Timeline.XpAt15 != null);
        }
    }

    [Fact]
    public void Los_campos_de_challenges_estan_presentes_en_todas_las_partidas_validas()
    {
        var participantes = RiotFixtures.CargarTodas().Where(p => !p.IsRemake).SelectMany(p => p.Participants).ToList();

        participantes.Should().HaveCount(70);
        participantes.Should().OnlyContain(p =>
            p.Stats.KillParticipation != null && p.Stats.TeamDamagePercentage != null && p.Stats.ControlWardsPlaced != null);
    }
}
