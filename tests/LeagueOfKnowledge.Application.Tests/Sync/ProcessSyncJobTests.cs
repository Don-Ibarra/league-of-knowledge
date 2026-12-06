using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Sync;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Sync;
using LeagueOfKnowledge.Domain.Tests.Builders;

namespace LeagueOfKnowledge.Application.Tests.Sync;

public class ProcessSyncJobTests
{
    private readonly IRiotGateway _riot = Substitute.For<IRiotGateway>();
    private readonly IMatchPayloadParser _parser = Substitute.For<IMatchPayloadParser>();
    private readonly IAccountRepository _cuentas = Substitute.For<IAccountRepository>();
    private readonly IMatchRepository _partidas = Substitute.For<IMatchRepository>();
    private readonly ISyncJobRepository _jobs = Substitute.For<ISyncJobRepository>();
    private readonly IUnitOfWork _unidad = Substitute.For<IUnitOfWork>();
    private readonly CacheSinMemoria _cache = new();
    private readonly TrackedAccount _cuenta = Escenario.Cuenta();

    public ProcessSyncJobTests()
    {
        _cuentas.GetAsync(_cuenta.Id, Arg.Any<CancellationToken>()).Returns(_cuenta);
        _partidas.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<MatchId>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<MatchId>());
        _riot.GetRankedMatchIdsAsync(default!, default, default, default, default, default).ReturnsForAnyArgs([]);
        _riot.GetMatchJsonAsync(Arg.Any<MatchId>(), Arg.Any<CancellationToken>()).Returns(ci => ci.Arg<MatchId>().Value);
        _riot.GetTimelineJsonAsync(Arg.Any<MatchId>(), Arg.Any<CancellationToken>()).Returns("{timeline}");
        _riot.GetRankEntriesAsync(default!, default, default).ReturnsForAnyArgs([]);
        _parser.Parse(Arg.Any<string>(), Arg.Any<string?>())
            .Returns(ci => MatchBuilder.Nueva().ConId(ci.ArgAt<string>(0)).Build());
    }

    private ProcessSyncJobHandler Handler() =>
        new(_riot, _parser, _cuentas, _partidas, _jobs, _unidad, _cache, Escenario.Reloj());

    private SyncJob Job(SyncMode modo = SyncMode.Initial)
    {
        var job = SyncJob.Create(_cuenta.Id, modo, Escenario.Ahora.AddMinutes(-1));
        _jobs.GetAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);
        return job;
    }

    private static List<MatchId> Ids(int desde, int cantidad) =>
        Enumerable.Range(desde, cantidad).Select(i => new MatchId($"LA2_{i}")).ToList();

    private void ColaDevuelve(Queue cola, params List<MatchId>[] paginas)
    {
        for (var i = 0; i < paginas.Length; i++)
        {
            _riot.GetRankedMatchIdsAsync(Escenario.PuuidCuenta, cola, Arg.Any<DateTimeOffset>(), i * 100, 100, Arg.Any<CancellationToken>())
                .Returns(paginas[i]);
        }
    }

    private Task Procesar(SyncJob job, CancellationToken ct = default) =>
        Handler().Handle(new ProcessSyncJobCommand(job.Id), ct);

    [Fact]
    public async Task Descarga_las_partidas_ranked_de_ambas_colas_del_ultimo_anio()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 2));
        ColaDevuelve(Queue.Flex, Ids(10, 3));
        var job = Job();

        await Procesar(job);

        var desde = Escenario.Ahora.AddDays(-365);
        await _riot.Received(1).GetRankedMatchIdsAsync(Escenario.PuuidCuenta, Queue.Solo, desde, 0, 100, Arg.Any<CancellationToken>());
        await _riot.Received(1).GetRankedMatchIdsAsync(Escenario.PuuidCuenta, Queue.Flex, desde, 0, 100, Arg.Any<CancellationToken>());
        job.Status.Should().Be(SyncStatus.Completed);
        (job.Discovered, job.Downloaded, job.FailedMatches).Should().Be((5, 5, 0));
        job.StartedAt.Should().Be(Escenario.Ahora);
        job.FinishedAt.Should().Be(Escenario.Ahora);
        _partidas.Received(5).Add(Arg.Any<Match>(), Arg.Any<string>(), "{timeline}", Escenario.Ahora);
    }

    [Fact]
    public async Task Pagina_de_a_100_hasta_que_una_pagina_viene_incompleta()
    {
        ColaDevuelve(Queue.Flex, Ids(1, 100), Ids(101, 100), Ids(201, 30));
        var job = Job();

        await Procesar(job);

        await _riot.Received(3).GetRankedMatchIdsAsync(Escenario.PuuidCuenta, Queue.Flex, Arg.Any<DateTimeOffset>(),
            Arg.Is<int>(s => s == 0 || s == 100 || s == 200), 100, Arg.Any<CancellationToken>());
        job.Discovered.Should().Be(230);
    }

    [Fact]
    public async Task Saltea_las_partidas_que_ya_estan_guardadas()
    {
        ColaDevuelve(Queue.Flex, Ids(1, 4));
        _partidas.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<MatchId>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<MatchId>(Ids(1, 3)));
        var job = Job();

        await Procesar(job);

        await _riot.Received(1).GetMatchJsonAsync(Arg.Any<MatchId>(), Arg.Any<CancellationToken>());
        await _riot.Received(1).GetMatchJsonAsync(new MatchId("LA2_4"), Arg.Any<CancellationToken>());
        (job.Discovered, job.Downloaded).Should().Be((1, 1));
    }

    [Fact]
    public async Task Reanuda_un_job_que_quedo_corriendo_sin_reiniciarlo_ni_duplicar_partidas()
    {
        var job = Job();
        job.Start(Escenario.Ahora.AddHours(-1));
        job.RegisterDiscovered(5);
        job.RegisterDownloaded();
        job.RegisterDownloaded();
        ColaDevuelve(Queue.Flex, Ids(1, 5));
        _partidas.GetExistingIdsAsync(Arg.Any<IReadOnlyCollection<MatchId>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<MatchId>(Ids(1, 2)));

        await Procesar(job);

        job.StartedAt.Should().Be(Escenario.Ahora.AddHours(-1), "un job reanudado conserva su inicio");
        (job.Discovered, job.Downloaded, job.Status).Should().Be((5, 5, SyncStatus.Completed));
        _partidas.Received(3).Add(Arg.Any<Match>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset>());
    }

    [Fact]
    public async Task Al_reanudar_suma_las_partidas_nuevas_que_aparecieron()
    {
        var job = Job();
        job.Start(Escenario.Ahora.AddHours(-1));
        job.RegisterDiscovered(2);
        ColaDevuelve(Queue.Flex, Ids(1, 3));

        await Procesar(job);

        (job.Discovered, job.Downloaded).Should().Be((3, 3));
    }

    [Fact]
    public async Task Sin_timeline_la_partida_se_guarda_igual()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 1));
        _riot.GetTimelineJsonAsync(Arg.Any<MatchId>(), Arg.Any<CancellationToken>()).Returns((string?)null);
        var job = Job();

        await Procesar(job);

        _parser.Received(1).Parse("LA2_1", null);
        _partidas.Received(1).Add(Arg.Any<Match>(), "LA2_1", null, Escenario.Ahora);
        job.Downloaded.Should().Be(1);
    }

    [Fact]
    public async Task Una_partida_que_falla_se_cuenta_como_error_y_la_sincronizacion_sigue()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 3));
        _riot.GetMatchJsonAsync(new MatchId("LA2_2"), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new RiotGatewayException(RiotFailure.Unavailable, "503 de Riot")));
        var job = Job();

        await Procesar(job);

        (job.Downloaded, job.FailedMatches, job.Status).Should().Be((2, 1, SyncStatus.Completed));
    }

    [Fact]
    public async Task Un_payload_invalido_se_cuenta_como_error()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 2));
        _parser.Parse("LA2_1", Arg.Any<string?>())
            .Returns(_ => throw new LeagueOfKnowledge.Domain.Common.DomainValidationException("Match.Participantes", "9 participantes"));
        var job = Job();

        await Procesar(job);

        (job.Downloaded, job.FailedMatches).Should().Be((1, 1));
        _partidas.Received(1).Add(Arg.Any<Match>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<DateTimeOffset>());
    }

    [Fact]
    public async Task Una_clave_de_Riot_vencida_marca_el_job_como_fallido_con_un_motivo_legible()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 3));
        _riot.GetMatchJsonAsync(new MatchId("LA2_2"), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new RiotGatewayException(RiotFailure.InvalidApiKey, "403 Forbidden")));
        var job = Job();

        await Procesar(job);

        job.Status.Should().Be(SyncStatus.Failed);
        job.FailureReason.Should().Be("La clave de Riot es inválida o está vencida.");
        job.Downloaded.Should().Be(1);
        _cache.Invalidadas.Should().BeEmpty();
        _cuenta.LastSyncedAt.Should().BeNull();
        await _unidad.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Un_403_de_Cloudflare_falla_como_error_de_configuracion()
    {
        _riot.GetRankedMatchIdsAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<MatchId>>(new RiotGatewayException(RiotFailure.ClientMisconfigured, "error code: 1010")));
        var job = Job();

        await Procesar(job);

        job.Status.Should().Be(SyncStatus.Failed);
        job.FailureReason.Should().Contain("configuración");
    }

    [Theory]
    [InlineData(RiotFailure.Unavailable)]
    [InlineData(RiotFailure.NotFound)]
    public async Task Si_Riot_no_responde_al_listar_las_partidas_el_job_falla_con_un_motivo_legible(RiotFailure falla)
    {
        _riot.GetRankedMatchIdsAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<MatchId>>(
                new RiotGatewayException(falla, "Riot respondió 503 en /lol/match/v5/matches/by-puuid/x/ids.")));
        var job = Job();

        await Procesar(job);

        job.Status.Should().Be(SyncStatus.Failed);
        job.FailureReason.Should().Be(ProcessSyncJobHandler.RiotUnavailableReason).And.NotContain("/lol/");
        job.FinishedAt.Should().Be(Escenario.Ahora);
        _cache.Invalidadas.Should().BeEmpty();
        await _unidad.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Al_terminar_guarda_el_rango_marca_la_cuenta_e_invalida_el_cache()
    {
        _riot.GetRankEntriesAsync(Escenario.PuuidCuenta, Platform.LA2, Arg.Any<CancellationToken>())
            .Returns([new RankEntry(Queue.Flex, Tier.Platinum, Division.III, 55, 120, 100)]);
        var job = Job();

        await Procesar(job);

        _cuenta.CurrentRank(Queue.Flex)!.Should().BeEquivalentTo(new { Tier = Tier.Platinum, LeaguePoints = 55, TakenAt = Escenario.Ahora });
        _cuenta.LastSyncedAt.Should().Be(Escenario.Ahora);
        _cache.Invalidadas.Should().Equal(_cuenta.Id);
    }

    [Fact]
    public async Task Si_el_rango_no_esta_disponible_la_sincronizacion_termina_igual()
    {
        _riot.GetRankEntriesAsync(default!, default, default)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<RankEntry>>(new RiotGatewayException(RiotFailure.Unavailable, "503")));
        var job = Job();

        await Procesar(job);

        job.Status.Should().Be(SyncStatus.Completed);
        _cuenta.RankSnapshots.Should().BeEmpty();
    }

    [Fact]
    public async Task Incremental_descarga_desde_la_ultima_partida_guardada()
    {
        var ultima = Escenario.Ahora.AddDays(-3);
        _partidas.GetLatestStartForAccountAsync(_cuenta.PuuidHash, Arg.Any<CancellationToken>()).Returns(ultima);

        await Procesar(Job(SyncMode.Incremental));

        await _riot.Received(1).GetRankedMatchIdsAsync(Escenario.PuuidCuenta, Queue.Flex, ultima, 0, 100, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Incremental_sin_historial_se_comporta_como_inicial()
    {
        _partidas.GetLatestStartForAccountAsync(_cuenta.PuuidHash, Arg.Any<CancellationToken>()).Returns((DateTimeOffset?)null);

        await Procesar(Job(SyncMode.Incremental));

        await _riot.Received(1).GetRankedMatchIdsAsync(Escenario.PuuidCuenta, Queue.Flex, Escenario.Ahora.AddDays(-365), 0, 100,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task El_apagado_del_host_no_marca_el_job_como_fallido()
    {
        ColaDevuelve(Queue.Solo, Ids(1, 3));
        using var apagado = new CancellationTokenSource();
        _riot.GetMatchJsonAsync(new MatchId("LA2_2"), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            apagado.Cancel();
            return Task.FromCanceled<string>(apagado.Token);
        });
        var job = Job();

        var accion = () => Procesar(job, apagado.Token);

        await accion.Should().ThrowAsync<OperationCanceledException>();
        job.Status.Should().Be(SyncStatus.Running, "ADR-005: se re-encola al reiniciar");
        job.Downloaded.Should().Be(1);
    }

    [Fact]
    public async Task Un_job_terminado_no_se_vuelve_a_procesar()
    {
        var job = Job();
        job.Fail("motivo", Escenario.Ahora);

        await Procesar(job);

        await _riot.DidNotReceiveWithAnyArgs().GetRankedMatchIdsAsync(default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Si_la_cuenta_ya_no_existe_el_job_falla()
    {
        var job = SyncJob.Create(Guid.NewGuid(), SyncMode.Initial, Escenario.Ahora);
        _jobs.GetAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);

        await Procesar(job);

        job.Status.Should().Be(SyncStatus.Failed);
    }
}
