using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Domain.Tests.Analysis;

public class MetricCatalogTests
{
    private static readonly MetricId[] Comunes =
        [MetricId.KillParticipation, MetricId.DeathsPerMin, MetricId.DamageShare, MetricId.GoldPerMin, MetricId.VisionPerMin, MetricId.GoldAt15];

    public static TheoryData<Role> TodosLosRoles() => new(Enum.GetValues<Role>());

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public void Cada_rol_incluye_las_metricas_comunes_sin_duplicados(Role rol)
    {
        var metricas = MetricCatalog.ForRole(rol).Select(m => m.Definition.Id).ToList();

        metricas.Should().Contain(Comunes).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(Role.Top, new[] { MetricId.CsAt10, MetricId.XpAt15, MetricId.SoloKills, MetricId.TurretPlatesTaken, MetricId.DamageToBuildings })]
    [InlineData(Role.Jungle, new[] { MetricId.JungleCsPerMin, MetricId.ObjectiveDamage, MetricId.EpicMonsterKills, MetricId.ControlWardsPlaced, MetricId.XpAt15 })]
    [InlineData(Role.Mid, new[] { MetricId.CsAt10, MetricId.CsPerMin, MetricId.SoloKills, MetricId.DamagePerMin })]
    [InlineData(Role.Bottom, new[] { MetricId.CsPerMin, MetricId.CsAt10, MetricId.DamagePerGold })]
    [InlineData(Role.Support, new[] { MetricId.ControlWardsPlaced, MetricId.WardsKilled, MetricId.CcTimePerMin, MetricId.AssistsPerMin })]
    public void Cada_rol_incluye_sus_metricas_especificas(Role rol, MetricId[] especificas)
    {
        MetricCatalog.ForRole(rol).Select(m => m.Definition.Id).Should().Contain(especificas);
    }

    [Fact]
    public void Las_metricas_especificas_de_un_rol_no_aparecen_en_otro()
    {
        MetricCatalog.ForRole(Role.Support).Select(m => m.Definition.Id).Should().NotContain(MetricId.JungleCsPerMin);
        MetricCatalog.ForRole(Role.Jungle).Select(m => m.Definition.Id).Should().NotContain(MetricId.WardsKilled);
    }

    [Theory]
    [InlineData(Role.Support, MetricId.VisionPerMin)]
    [InlineData(Role.Bottom, MetricId.DamageShare)]
    public void Algunas_metricas_pesan_doble_en_su_rol(Role rol, MetricId metrica)
    {
        MetricCatalog.ForRole(rol).Single(m => m.Definition.Id == metrica).Weight.Should().Be(2);
        MetricCatalog.ForRole(Role.Mid).Single(m => m.Definition.Id == metrica).Weight.Should().Be(1);
    }

    [Fact]
    public void Declara_sentido_y_si_requiere_timeline()
    {
        MetricCatalog.Get(MetricId.DeathsPerMin).Direction.Should().Be(MetricDirection.LowerIsBetter);
        MetricCatalog.Get(MetricId.GoldPerMin).Direction.Should().Be(MetricDirection.HigherIsBetter);
        MetricCatalog.Get(MetricId.GoldAt15).RequiresTimeline.Should().BeTrue();
        MetricCatalog.Get(MetricId.CsAt10).RequiresTimeline.Should().BeTrue();
        MetricCatalog.Get(MetricId.KillParticipation).RequiresTimeline.Should().BeFalse();
        MetricCatalog.All.Should().HaveCount(Enum.GetValues<MetricId>().Length);
    }

    [Fact]
    public void Calcula_metricas_por_minuto_con_la_duracion_de_la_partida()
    {
        var partida = MatchBuilder.Nueva().ConDuracion(TimeSpan.FromMinutes(30))
            .ConCuenta(Role.Mid, ajuste: p => p.ConStats(s => s with { Deaths = 6, GoldEarned = 12000 })).Build();
        var cuenta = partida.FindParticipant(MatchBuilder.CuentaHash)!;

        MetricCatalog.Get(MetricId.DeathsPerMin).Measure(partida, cuenta)!.Value.Should().BeApproximately(0.2, 1e-9);
        MetricCatalog.Get(MetricId.GoldPerMin).Measure(partida, cuenta)!.Value.Should().BeApproximately(400, 1e-9);
    }

    [Fact]
    public void Sin_challenges_la_participacion_en_kills_se_calcula_con_las_kills_del_equipo()
    {
        var partida = MatchBuilder.Nueva()
            .ConCuenta(Role.Mid, ajuste: p => p.ConStats(s => s with { KillParticipation = null, Kills = 4, Assists = 2 }))
            .Build();
        var cuenta = partida.FindParticipant(MatchBuilder.CuentaHash)!;
        var killsDelEquipo = partida.Participants.Where(p => p.Team == cuenta.Team).Sum(p => p.Stats.Kills);

        MetricCatalog.Get(MetricId.KillParticipation).Measure(partida, cuenta)!.Value
            .Should().BeApproximately(6.0 / killsDelEquipo, 1e-9);
    }

    [Fact]
    public void Sin_challenges_el_porcentaje_de_dano_se_calcula_con_el_dano_del_equipo()
    {
        var partida = MatchBuilder.Nueva()
            .ConCuenta(Role.Bottom, ajuste: p => p.ConStats(s => s with { TeamDamagePercentage = null, DamageToChampions = 30000 }))
            .Build();
        var cuenta = partida.FindParticipant(MatchBuilder.CuentaHash)!;
        var danoDelEquipo = partida.Participants.Where(p => p.Team == cuenta.Team).Sum(p => p.Stats.DamageToChampions);

        MetricCatalog.Get(MetricId.DamageShare).Measure(partida, cuenta)!.Value
            .Should().BeApproximately(30000.0 / danoDelEquipo, 1e-9);
    }

    [Fact]
    public void Una_metrica_de_timeline_sin_timeline_es_nula_y_no_cero()
    {
        var partida = MatchBuilder.Nueva().SinTimeline().Build();
        var cuenta = partida.FindParticipant(MatchBuilder.CuentaHash)!;

        MetricCatalog.Get(MetricId.GoldAt15).Measure(partida, cuenta).Should().BeNull();
        MetricCatalog.Get(MetricId.GoldPerMin).Measure(partida, cuenta).Should().NotBeNull();
    }

    [Fact]
    public void Una_partida_que_no_llego_al_minuto_15_no_tiene_oro_al_15()
    {
        var partida = MatchBuilder.Nueva()
            .ConCuenta(Role.Mid, ajuste: p => p.ConTimeline(t => t with { GoldAt15 = null }))
            .Build();

        MetricCatalog.Get(MetricId.GoldAt15).Measure(partida, partida.FindParticipant(MatchBuilder.CuentaHash)!).Should().BeNull();
    }
}
