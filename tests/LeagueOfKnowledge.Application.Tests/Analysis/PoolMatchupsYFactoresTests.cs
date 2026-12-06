using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Tests.Analysis;

public class FactoresDeVictoriaEnElReporteTests : ConsultaDeAnalisis
{
    private Task<RoleReportDto> Consultar(Role rol) =>
        new GetRoleReportHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetRoleReportQuery(Cuenta.Id, rol, AnalysisFilter.All), CancellationToken.None);

    private void AgregarConOro(int cantidad, bool ganadas, int oroAl15) =>
        Agregar(cantidad, Role.Mid, ganadas ? cantidad : 0, ajuste: p => p.ConTimeline(t => t with { GoldAt15 = oroAl15 }));

    [Fact]
    public async Task Incluye_los_factores_de_victoria_del_rol_con_su_explicacion()
    {
        AgregarConOro(5, true, 6000);
        AgregarConOro(5, true, 6100);
        AgregarConOro(5, false, 4800);
        AgregarConOro(5, false, 4900);

        var factores = (await Consultar(Role.Mid)).WinFactors;

        (factores.Wins, factores.Losses, factores.IsSampleSufficient).Should().Be((10, 10, true));
        var oro = factores.Factors[0];
        (oro.Metric, oro.IsLaneDiff, oro.IsRelevant).Should().Be((MetricId.GoldAt15, true, true));
        (oro.WinMean, oro.LossMean).Should().Be((850, -350));
        oro.MetricName.Should().Be("oro al minuto 15");
        factores.Explanation.Should().StartWith("En mid, cuando ganás sacás +850 de oro al minuto 15 sobre tu rival; cuando perdés, −350.");
    }

    [Fact]
    public async Task Sin_8_victorias_y_8_derrotas_lo_informa_sin_factores()
    {
        Agregar(5, Role.Mid, 3);

        var factores = (await Consultar(Role.Mid)).WinFactors;

        factores.IsSampleSufficient.Should().BeFalse();
        (factores.RequiredWins, factores.RequiredLosses).Should().Be((8, 8));
        factores.Factors.Should().BeEmpty();
        factores.Explanation.Should().Contain("hacen falta al menos 8");
    }

    [Fact]
    public async Task Suma_los_insights_de_Pool_y_Matchup_del_rol_con_el_nombre_del_campeon()
    {
        Agregar(12, Role.Support, 11, Brand);

        var reporte = await Consultar(Role.Support);

        var pool = reporte.Insights.Single(i => i.Type == InsightType.Pool);
        (pool.ChampionId, pool.ChampionName).Should().Be((Brand, "Brand"));
        pool.Segment.Should().Be("con Brand en soporte");
        pool.Text.Should().StartWith("Con Brand en soporte llevás +10 victorias netas en 12 partidas");
    }
}

public class GetChampionPoolTests : ConsultaDeAnalisis
{
    private Task<ChampionPoolDto> Consultar(Role rol, string? campeon = null) =>
        new GetChampionPoolHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetChampionPoolQuery(Cuenta.Id, rol, AnalysisFilter.All, campeon), CancellationToken.None);

    [Fact]
    public async Task Devuelve_el_pool_del_rol_con_nombres_clasificacion_y_tendencia()
    {
        Agregar(12, Role.Support, 11, Brand);
        Agregar(3, Role.Support, 1, Jinx);
        Agregar(5, Role.Mid, 5, Brand);

        var pool = await Consultar(Role.Support);

        pool.Role.Should().Be(Role.Support);
        pool.Champions.Select(c => (c.ChampionId, c.Name, c.Games, c.Tier)).Should().Equal(
            (Brand, "Brand", 12, ChampionTier.Fuerte),
            (Jinx, "Jinx", 3, ChampionTier.SinEvidencia));
        var brand = pool.Champions[0];
        (brand.Wins, brand.Losses, brand.NetWins).Should().Be((11, 1, 10));
        brand.GoldAt15LaneDiff.Should().Be(0, "con la timeline por defecto los dos llegan al 15 con 5200");
        brand.Trend.Should().BeNull("hacen falta 20 partidas");
        pool.Insights.Should().ContainSingle(i => i.Type == InsightType.Pool && i.ChampionId == Brand);
    }

    [Fact]
    public async Task Informa_la_tendencia_desde_20_partidas()
    {
        Agregar(10, Role.Support, 2, Brand);
        Agregar(10, Role.Support, 8, Brand, desde: Escenario.Ahora.AddDays(-5));

        var brand = (await Consultar(Role.Support)).Champions.Single();

        brand.Trend.Should().NotBeNull();
        brand.Trend!.EarlierWinRate.Should().BeApproximately(0.2, 1e-9);
        brand.Trend.RecentWinRate.Should().BeApproximately(0.8, 1e-9);
        brand.Trend.Change.Should().BeApproximately(0.6, 1e-9);
    }

    [Theory]
    [InlineData("bránd")]
    [InlineData("BRAND")]
    public async Task Filtra_por_nombre_de_campeon_sin_importar_mayusculas_ni_tildes(string nombre)
    {
        Agregar(12, Role.Support, 11, Brand);
        Agregar(3, Role.Support, 1, Jinx);

        var pool = await Consultar(Role.Support, nombre);

        pool.Champions.Should().ContainSingle().Which.ChampionId.Should().Be(Brand);
        pool.Insights.Should().OnlyContain(i => i.ChampionId == Brand);
    }

    [Fact]
    public async Task Cachea_por_rol_y_filtro_y_filtra_el_nombre_despues()
    {
        Agregar(3, Role.Support, 1, Brand);

        await Consultar(Role.Support, "Brand");

        Cache.Pedidos.Should().ContainSingle().Which.Key.Should().Be($"champion-pool|Support|{AnalysisFilter.All.CacheKey}");
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound()
    {
        var accion = () => new GetChampionPoolHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetChampionPoolQuery(Guid.NewGuid(), Role.Mid, AnalysisFilter.All), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public void El_validador_rechaza_un_rol_invalido_y_nombres_largos()
    {
        var validador = new GetChampionPoolValidator();

        validador.Validate(new GetChampionPoolQuery(Guid.NewGuid(), (Role)42, AnalysisFilter.All)).IsValid.Should().BeFalse();
        validador.Validate(new GetChampionPoolQuery(Guid.NewGuid(), Role.Mid, AnalysisFilter.All, new string('a', 51))).IsValid.Should().BeFalse();
        validador.Validate(new GetChampionPoolQuery(Guid.NewGuid(), Role.Mid, AnalysisFilter.All, "Lee Sin")).IsValid.Should().BeTrue();
    }
}

public class GetMatchupsTests : ConsultaDeAnalisis
{
    private Task<MatchupsDto> Consultar(Role rol) =>
        new GetMatchupsHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetMatchupsQuery(Cuenta.Id, rol, AnalysisFilter.All), CancellationToken.None);

    [Fact]
    public async Task Agrupa_por_clase_del_rival_de_linea_y_genera_insights_de_Matchup()
    {
        Agregar(16, Role.Mid, 1, Brand, rival: Jinx);
        Agregar(2, Role.Mid, 2, Brand);

        var matchups = await Consultar(Role.Mid);

        var tiradores = matchups.ByOpponentClass.Should().ContainSingle().Subject;
        (tiradores.OpponentClass, tiradores.Games, tiradores.Wins, tiradores.NetWins).Should().Be((ChampionClass.Marksman, 16, 1, -14));
        matchups.GamesWithoutOpponentClass.Should().Be(2, "el rival por defecto no está en el catálogo");
        matchups.Champions.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { ChampionId = Brand, Name = "Brand", Games = 16, Profile = MatchupProfile.SinEvidencia });
        var insight = matchups.Insights.Should().ContainSingle().Subject;
        (insight.Type, insight.OpponentClass, insight.SuggestsAbandoning).Should().Be((InsightType.Matchup, ChampionClass.Marksman, false));
        insight.Text.Should().StartWith("Contra tiradores en mid llevás −14 victorias netas en 16 partidas");
    }

    [Fact]
    public async Task Cachea_por_rol_y_filtro()
    {
        await Consultar(Role.Top);

        Cache.Pedidos.Should().ContainSingle().Which.Key.Should().Be($"matchups|Top|{AnalysisFilter.All.CacheKey}");
    }

    [Fact]
    public void El_validador_rechaza_un_rol_invalido()
    {
        new GetMatchupsValidator().Validate(new GetMatchupsQuery(Guid.NewGuid(), (Role)42, AnalysisFilter.All)).IsValid.Should().BeFalse();
    }
}
