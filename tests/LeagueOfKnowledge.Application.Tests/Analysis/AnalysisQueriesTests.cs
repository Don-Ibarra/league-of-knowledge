using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Insights;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Application.Tests.Analysis;

/// <summary>Base común: cuenta existente, partidas sintéticas y catálogo con Brand (mago, soporte en soporte).</summary>
public abstract class ConsultaDeAnalisis
{
    protected const int Brand = 63;
    protected const int Jinx = 222;

    protected readonly IAccountRepository Cuentas = Substitute.For<IAccountRepository>();
    protected readonly IMatchRepository Partidas = Substitute.For<IMatchRepository>();
    protected readonly IChampionRepository Campeones = Substitute.For<IChampionRepository>();
    protected readonly CacheSinMemoria Cache = new();
    protected readonly TrackedAccount Cuenta = Escenario.Cuenta();
    protected readonly List<Match> Guardadas = [];

    protected ConsultaDeAnalisis()
    {
        Cuentas.GetAsync(Cuenta.Id, Arg.Any<CancellationToken>()).Returns(Cuenta);
        Partidas.GetForAccountAsync(Cuenta.PuuidHash, Arg.Any<MatchFilter>(), Arg.Any<CancellationToken>()).Returns(_ => Guardadas);
        Campeones.GetClassCatalogAsync(Arg.Any<CancellationToken>()).Returns(new ChampionClassCatalog(
            [
                new Champion(Brand, "Brand", "Brand", ["Mage"], "Brand.png"),
                new Champion(Jinx, "Jinx", "Jinx", ["Marksman"], "Jinx.png"),
            ],
            [new ChampionClassOverride(Brand, Role.Support, ChampionClass.Support)]));
    }

    protected AccountAnalysisLoader Loader() => new(Cuentas, Partidas, Campeones);

    protected void Agregar(int cantidad, Role rol, int ganadas, int campeon = Brand, Queue cola = Queue.Flex,
        DateTimeOffset? desde = null, Action<ParticipantBuilder>? ajuste = null, int? rival = null)
    {
        var inicio = desde ?? Escenario.Ahora.AddDays(-10);
        Guardadas.AddRange(Enumerable.Range(0, cantidad).Select(i =>
        {
            var partida = MatchBuilder.Nueva()
                .EnCola(cola)
                .Empezada(inicio.AddHours(Guardadas.Count + i))
                .ConCuenta(rol, gana: i < ganadas, ajuste: p =>
                {
                    p.ConCampeon(campeon);
                    ajuste?.Invoke(p);
                });
            if (rival is { } campeonRival)
            {
                partida.ConRival(p => p.ConCampeon(campeonRival));
            }

            return partida.Build();
        }));
    }

    protected void AgregarRemake() =>
        Guardadas.Add(MatchBuilder.Nueva().Remake().Empezada(Escenario.Ahora.AddDays(-1)).ConCuenta(Role.Mid, ajuste: p => p.ConRol(null)).Build());
}

public class GetAccountSummaryTests : ConsultaDeAnalisis
{
    private Task<AccountSummaryDto> Consultar(AnalysisFilter? filtro = null) =>
        new GetAccountSummaryHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetAccountSummaryQuery(Cuenta.Id, filtro ?? AnalysisFilter.All), CancellationToken.None);

    [Fact]
    public async Task Resume_las_partidas_validas_excluyendo_remakes()
    {
        Agregar(16, Role.Jungle, 11);
        Agregar(4, Role.Mid, 1);
        AgregarRemake();

        var resumen = await Consultar();

        resumen.Should().BeEquivalentTo(new { Games = 20, Wins = 12, Losses = 8, NetWins = 4, RemakesExcluded = 1, Unclassifiable = 0 });
        resumen.WinRate.Value.Should().BeApproximately(0.6, 1e-9);
        resumen.WinRate.WilsonLower.Should().BeApproximately(new WinRate(12, 20).WilsonLower, 1e-12);
    }

    [Fact]
    public async Task Informa_la_distribucion_por_rol_y_el_rol_principal()
    {
        Agregar(15, Role.Jungle, 9);
        Agregar(5, Role.Support, 2);

        var resumen = await Consultar();

        resumen.PrincipalRole.Should().Be(Role.Jungle);
        resumen.Roles.Should().BeEquivalentTo(new[]
        {
            new { Role = Role.Jungle, Kind = RoleKind.Principal, Games = 15, Share = 0.75 },
            new { Role = Role.Support, Kind = RoleKind.Secundario, Games = 5, Share = 0.25 },
        }, o => o.WithStrictOrdering());
    }

    [Fact]
    public async Task Incluye_el_rango_actual_de_cada_cola()
    {
        Cuenta.AddRankSnapshot(new RankSnapshot(Queue.Solo, Tier.Silver, Division.I, 80, 20, 16, Escenario.Ahora));

        var resumen = await Consultar();

        resumen.CurrentRanks.Should().ContainSingle(r => r.Queue == Queue.Solo && r.Tier == Tier.Silver);
    }

    [Fact]
    public async Task Devuelve_los_3_insights_de_mayor_prioridad_con_su_texto()
    {
        Agregar(20, Role.Jungle, 15);
        Agregar(20, Role.Support, 4);
        Agregar(5, Role.Top, 2);

        var resumen = await Consultar();

        resumen.TopInsights.Should().HaveCount(3);
        resumen.TopInsights.Select(i => i.Priority).Should().BeInDescendingOrder();
        resumen.TopInsights.Should().OnlyContain(i => !string.IsNullOrWhiteSpace(i.Text) && !string.IsNullOrWhiteSpace(i.Segment));
    }

    [Fact]
    public async Task Pasa_los_filtros_de_cola_y_periodo_al_repositorio_y_los_usa_en_la_clave_del_cache()
    {
        var filtro = new AnalysisFilter(QueueFilter.Solo, Escenario.Ahora.AddDays(-30), Escenario.Ahora);

        await Consultar(filtro);

        await Partidas.Received(1).GetForAccountAsync(Cuenta.PuuidHash,
            new MatchFilter(Queue.Solo, Escenario.Ahora.AddDays(-30), Escenario.Ahora), Arg.Any<CancellationToken>());
        Cache.Pedidos.Should().ContainSingle(p => p.AccountId == Cuenta.Id && p.Key.Contains("Solo"));
    }

    [Fact]
    public async Task Sin_partidas_devuelve_ceros_y_sin_rol_principal()
    {
        var resumen = await Consultar();

        resumen.Games.Should().Be(0);
        resumen.PrincipalRole.Should().BeNull();
        resumen.WinRate.Should().BeEquivalentTo(new { Value = 0.0, WilsonLower = 0.0, WilsonUpper = 1.0 });
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound()
    {
        var accion = () => new GetAccountSummaryHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetAccountSummaryQuery(Guid.NewGuid(), AnalysisFilter.All), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public void El_validador_rechaza_periodos_invertidos_y_colas_fuera_del_enum()
    {
        var resultado = new GetAccountSummaryValidator().Validate(new GetAccountSummaryQuery(Cuenta.Id,
            new AnalysisFilter((QueueFilter)9, Escenario.Ahora, Escenario.Ahora.AddDays(-1))));

        resultado.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo("Filter.Queue", "Filter.To");
    }
}

public class GetRolesOverviewTests : ConsultaDeAnalisis
{
    private Task<RolesOverviewDto> Consultar() =>
        new GetRolesOverviewHandler(Loader(), Cache).Handle(new GetRolesOverviewQuery(Cuenta.Id, AnalysisFilter.All), CancellationToken.None);

    [Fact]
    public async Task Separa_por_rol_y_por_clase_dentro_del_rol_ordenados_por_partidas()
    {
        Agregar(10, Role.Bottom, 7, Jinx);
        Agregar(6, Role.Bottom, 2, Brand);
        Agregar(4, Role.Support, 3, Brand);

        var vista = await Consultar();

        vista.Roles.Select(r => r.Role).Should().Equal(Role.Bottom, Role.Support);
        var bot = vista.Roles[0];
        bot.Kind.Should().Be(RoleKind.Principal);
        bot.Stats.Should().BeEquivalentTo(new { Games = 16, Wins = 9, Losses = 7, NetWins = 2, IsSampleSufficient = true, RequiredGames = 15 });
        bot.Classes.Select(c => (c.ChampionClass, c.Stats.Games)).Should().Equal((ChampionClass.Marksman, 10), (ChampionClass.Mage, 6));
        vista.Roles[1].Classes.Should().ContainSingle().Which.ChampionClass.Should().Be(ChampionClass.Support, "override de Brand en soporte");
    }

    [Fact]
    public async Task Incluye_segmentos_por_cola_y_por_rol_principal_o_secundario()
    {
        Agregar(5, Role.Mid, 3, cola: Queue.Solo);
        Agregar(3, Role.Top, 1, cola: Queue.Flex);
        AgregarRemake();

        var vista = await Consultar();

        vista.Queues.Select(q => (q.Queue, q.Stats.Games)).Should().BeEquivalentTo([(Queue.Solo, 5), (Queue.Flex, 3)]);
        vista.RoleKinds.Select(k => (k.Kind, k.Stats.Games)).Should().BeEquivalentTo([(RoleKind.Principal, 5), (RoleKind.Secundario, 3)]);
        (vista.ValidGames, vista.RemakesExcluded).Should().Be((8, 1));
    }
}

public class GetRoleReportTests : ConsultaDeAnalisis
{
    private Task<RoleReportDto> Consultar(Role rol) =>
        new GetRoleReportHandler(Loader(), Cache, Escenario.Reloj())
            .Handle(new GetRoleReportQuery(Cuenta.Id, rol, AnalysisFilter.All), CancellationToken.None);

    [Fact]
    public async Task Compara_cada_metrica_del_rol_contra_el_rival_de_linea()
    {
        Agregar(16, Role.Mid, 8, ajuste: p => p.ConStats(s => s with { GoldEarned = 6000 }));

        var reporte = await Consultar(Role.Mid);

        reporte.LaneComparisons.Select(c => c.Metric).Should().BeEquivalentTo(MetricCatalog.ForRole(Role.Mid).Select(m => m.Definition.Id));
        var oro = reporte.LaneComparisons.Single(c => c.Metric == MetricId.GoldPerMin);
        oro.Should().BeEquivalentTo(new { Games = 16, PercentAhead = 0.0, MetricName = "oro por minuto", Direction = MetricDirection.HigherIsBetter });
        oro.MeanDiff.Should().BeApproximately((6000 - 11000) / 30.0, 1e-9);
    }

    [Fact]
    public async Task Incluye_solo_los_insights_del_rol_renderizados()
    {
        Agregar(16, Role.Mid, 8, ajuste: p => p.ConStats(s => s with { GoldEarned = 6000 }));
        Agregar(20, Role.Jungle, 15);

        var reporte = await Consultar(Role.Mid);

        reporte.Insights.Should().NotBeEmpty().And.OnlyContain(i => i.Role == Role.Mid);
        reporte.Insights.Should().Contain(i => i.Type == InsightType.Ajuste && i.Evidence.Metric == MetricId.GoldPerMin
            && i.Text.Contains("oro por minuto"));
    }

    [Fact]
    public async Task Un_rol_sin_partidas_devuelve_estadisticas_en_cero()
    {
        Agregar(5, Role.Mid, 3);

        var reporte = await Consultar(Role.Top);

        reporte.Stats.Games.Should().Be(0);
        reporte.Stats.IsSampleSufficient.Should().BeFalse();
        reporte.LaneComparisons.Should().BeEmpty();
        reporte.Insights.Should().BeEmpty();
    }

    [Fact]
    public void El_validador_rechaza_roles_fuera_del_enum()
    {
        new GetRoleReportValidator().Validate(new GetRoleReportQuery(Cuenta.Id, (Role)42, AnalysisFilter.All))
            .Errors.Should().ContainSingle(e => e.PropertyName == nameof(GetRoleReportQuery.Role));
    }
}

public class GetNetWinsCurveTests : ConsultaDeAnalisis
{
    private Task<NetWinsCurveDto> Consultar(Role? rol = null, NetWinsGranularity? granularidad = null) =>
        new GetNetWinsCurveHandler(Loader(), Cache)
            .Handle(new GetNetWinsCurveQuery(Cuenta.Id, AnalysisFilter.All, rol, granularidad), CancellationToken.None);

    [Fact]
    public async Task Con_granularidad_por_partida_devuelve_solo_los_puntos()
    {
        Agregar(4, Role.Mid, 3);

        var curva = await Consultar(granularidad: NetWinsGranularity.Match);

        (curva.Total, curva.Granularity).Should().Be((2, NetWinsGranularity.Match));
        curva.Points.Should().HaveCount(4);
        curva.Weekly.Should().BeEmpty();
    }

    [Fact]
    public async Task Con_granularidad_semanal_devuelve_solo_las_semanas()
    {
        Agregar(4, Role.Mid, 3);

        var curva = await Consultar(granularidad: NetWinsGranularity.Week);

        curva.Points.Should().BeEmpty();
        curva.Weekly.Sum(s => s.Games).Should().Be(4);
    }

    [Fact]
    public void El_validador_rechaza_granularidades_fuera_del_enum()
    {
        new GetNetWinsCurveValidator().Validate(new GetNetWinsCurveQuery(Cuenta.Id, AnalysisFilter.All, null, (NetWinsGranularity)9))
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Devuelve_la_serie_acumulada_y_semanal_sin_remakes()
    {
        Agregar(4, Role.Mid, 3);
        Agregar(2, Role.Top, 0);
        AgregarRemake();

        var curva = await Consultar();

        curva.Total.Should().Be(0);
        curva.Points.Should().HaveCount(6);
        curva.Points.Select(p => p.Cumulative).Should().Equal(1, 2, 3, 2, 1, 0);
        curva.Weekly.Sum(s => s.Games).Should().Be(6);
    }

    [Fact]
    public async Task Filtra_por_rol()
    {
        Agregar(4, Role.Mid, 3);
        Agregar(2, Role.Top, 0);

        var curva = await Consultar(Role.Top);

        curva.Total.Should().Be(-2);
        curva.Points.Should().HaveCount(2);
    }

    [Fact]
    public async Task No_cuenta_las_partidas_sin_rol()
    {
        Agregar(2, Role.Mid, 2);
        Guardadas.Add(MatchBuilder.Nueva().ConCuenta(Role.Mid, gana: true, ajuste: p => p.ConRol(null)).Build());

        (await Consultar()).Total.Should().Be(2);
    }

    [Fact]
    public void El_validador_rechaza_roles_fuera_del_enum()
    {
        new GetNetWinsCurveValidator().Validate(new GetNetWinsCurveQuery(Cuenta.Id, AnalysisFilter.All, (Role)42))
            .IsValid.Should().BeFalse();
    }
}

public class GetBreakPointsTests : ConsultaDeAnalisis
{
    private Task<BreakPointsDto> Consultar() =>
        new GetBreakPointsHandler(Loader(), Cache).Handle(new GetBreakPointsQuery(Cuenta.Id, AnalysisFilter.All), CancellationToken.None);

    [Fact]
    public async Task Con_menos_de_60_partidas_no_devuelve_puntos_e_informa_el_minimo()
    {
        Agregar(59, Role.Mid, 30);

        var resultado = await Consultar();

        resultado.Points.Should().BeEmpty();
        (resultado.Games, resultado.MinimumGames).Should().Be((59, 60));
    }

    [Fact]
    public async Task Explica_el_punto_de_quiebre_con_los_nombres_del_catalogo()
    {
        Agregar(40, Role.Mid, 0, Jinx);
        Agregar(40, Role.Support, 40, Brand, desde: Escenario.Ahora.AddDays(-5));

        var punto = (await Consultar()).Points.Should().ContainSingle().Subject;

        punto.GameNumber.Should().Be(41);
        (punto.NetPerGameBefore, punto.NetPerGameAfter).Should().Be((-1, 1));
        punto.ChampionsStarted.Should().ContainSingle().Which.Should().Be(new ChampionChangeDto(Brand, "Brand", 0, 30));
        punto.Roles.Should().ContainEquivalentOf(new RoleShareChangeDto(Role.Support, 0, 1));
        punto.Explanation.Should().Contain("empezaste a jugar Brand").And.Contain("dejaste de jugar Jinx").And.Contain("coincide con");
    }

    [Fact]
    public async Task Se_cachea_por_cuenta_y_filtro()
    {
        await Consultar();

        Cache.Pedidos.Should().ContainSingle().Which.Should().Be((Cuenta.Id, $"break-points|{AnalysisFilter.All.CacheKey}"));
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound()
    {
        var accion = () => new GetBreakPointsHandler(Loader(), Cache)
            .Handle(new GetBreakPointsQuery(Guid.NewGuid(), AnalysisFilter.All), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
    }
}
