using FluentAssertions;
using LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Analysis;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Domain.Sync;
using LeagueOfKnowledge.Domain.Tests.Builders;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using LeagueOfKnowledge.Infrastructure.Persistence;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Api.IntegrationTests.Persistencia;

public class RepositoriosTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private static TrackedAccount NuevaCuenta() =>
        TrackedAccount.Register(new Puuid(new string('c', Puuid.Length)), RiotId.Parse("DON IBARRA#TAXI"), Platform.LA2, Ahora);

    private static async Task Guardar(LeagueOfKnowledgeDbContext contexto) => await ((IUnitOfWork)contexto).SaveChangesAsync(default);

    [Fact]
    public async Task El_modelo_no_tiene_cambios_sin_migracion()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        await using var contexto = bd.NuevoContexto();

        contexto.Database.HasPendingModelChanges().Should().BeFalse("cada cambio de modelo necesita su migración");
    }

    [Fact]
    public async Task La_migracion_inicial_siembra_los_overrides_de_hibridos_en_soporte()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        await using var contexto = bd.NuevoContexto();

        var overrides = await new ChampionRepository(contexto).GetOverridesAsync(default);

        overrides.Should().HaveCount(6).And.OnlyContain(o => o.Role == Role.Support && o.Class == ChampionClass.Support);
        overrides.Select(o => o.ChampionId).Should().BeEquivalentTo([99, 25, 147, 143, 63, 80]);
    }

    [Fact]
    public async Task Guarda_y_recupera_una_cuenta_con_sus_snapshots_de_rango()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = NuevaCuenta();
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Gold, Division.II, 40, 10, 8, Ahora));
        cuenta.AddRankSnapshot(new RankSnapshot(Queue.Solo, Tier.Master, null, 120, 60, 40, Ahora.AddDays(1)));
        cuenta.MarkSynced(Ahora.AddHours(2));
        await using (var contexto = bd.NuevoContexto())
        {
            new AccountRepository(contexto).Add(cuenta);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var repositorio = new AccountRepository(lectura);
        var leida = await repositorio.GetAsync(cuenta.Id, default);

        leida.Should().NotBeNull();
        leida!.RiotId.Should().Be(cuenta.RiotId);
        leida.Puuid.Should().Be(cuenta.Puuid);
        (leida.Platform, leida.RegisteredAt, leida.LastSyncedAt).Should().Be((Platform.LA2, Ahora, Ahora.AddHours(2)));
        leida.RankSnapshots.Should().BeEquivalentTo(cuenta.RankSnapshots);
        (await repositorio.FindByPuuidAsync(cuenta.Puuid, default))!.Id.Should().Be(cuenta.Id);
    }

    [Fact]
    public async Task Agrega_snapshots_a_una_cuenta_existente()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = NuevaCuenta();
        await using (var contexto = bd.NuevoContexto())
        {
            new AccountRepository(contexto).Add(cuenta);
            await Guardar(contexto);
        }

        await using (var contexto = bd.NuevoContexto())
        {
            var leida = await new AccountRepository(contexto).GetAsync(cuenta.Id, default);
            leida!.AddRankSnapshot(new RankSnapshot(Queue.Flex, Tier.Emerald, Division.IV, 0, 1, 0, Ahora));
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        (await new AccountRepository(lectura).GetAsync(cuenta.Id, default))!.CurrentRank(Queue.Flex)!.Tier.Should().Be(Tier.Emerald);
    }

    [Fact]
    public async Task Guarda_el_progreso_de_un_job_y_lo_encuentra_como_activo()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = NuevaCuenta();
        var job = SyncJob.Create(cuenta.Id, SyncMode.Incremental, Ahora);
        job.Start(Ahora.AddSeconds(1));
        job.RegisterDiscovered(10);
        job.RegisterDownloaded();
        job.RegisterFailure();
        await using (var contexto = bd.NuevoContexto())
        {
            new AccountRepository(contexto).Add(cuenta);
            new SyncJobRepository(contexto).Add(job);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var repositorio = new SyncJobRepository(lectura);
        var leido = await repositorio.GetActiveForAccountAsync(cuenta.Id, default);

        leido.Should().BeEquivalentTo(new
        {
            job.Id, Mode = SyncMode.Incremental, Status = SyncStatus.Running, Discovered = 10, Downloaded = 1, FailedMatches = 1,
            CreatedAt = Ahora, StartedAt = Ahora.AddSeconds(1),
        });
        (await repositorio.GetActiveAsync(default)).Should().ContainSingle(j => j.Id == job.Id);
    }

    [Fact]
    public async Task La_base_no_admite_dos_jobs_activos_para_la_misma_cuenta()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = NuevaCuenta();
        await using (var contexto = bd.NuevoContexto())
        {
            new AccountRepository(contexto).Add(cuenta);
            new SyncJobRepository(contexto).Add(SyncJob.Create(cuenta.Id, SyncMode.Initial, Ahora));
            await Guardar(contexto);
        }

        await using var otro = bd.NuevoContexto();
        new SyncJobRepository(otro).Add(SyncJob.Create(cuenta.Id, SyncMode.Initial, Ahora));

        var accion = () => Guardar(otro);

        var error = await accion.Should().ThrowAsync<DbUpdateException>();
        DatabaseSetup.IsActiveSyncJobConflict(error.Which).Should().BeTrue("la Api lo traduce a 409");
    }

    [Fact]
    public async Task Un_job_terminado_no_bloquea_uno_nuevo()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var cuenta = NuevaCuenta();
        var viejo = SyncJob.Create(cuenta.Id, SyncMode.Initial, Ahora);
        viejo.Fail("La clave de Riot es inválida o está vencida.", Ahora);
        await using var contexto = bd.NuevoContexto();
        new AccountRepository(contexto).Add(cuenta);
        new SyncJobRepository(contexto).Add(viejo);
        new SyncJobRepository(contexto).Add(SyncJob.Create(cuenta.Id, SyncMode.Initial, Ahora));

        var accion = () => Guardar(contexto);

        await accion.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Las_partidas_reales_se_guardan_y_se_recuperan_sin_perder_datos()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var originales = RiotFixtures.CargarTodas();
        await using (var contexto = bd.NuevoContexto())
        {
            var repositorio = new MatchRepository(contexto);
            foreach (var partida in originales)
            {
                repositorio.Add(partida, PayloadCrudo("matches", partida.Id), PayloadCrudo("timelines", partida.Id), Ahora);
            }

            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var leidas = await new MatchRepository(lectura).GetForAccountAsync(RiotFixtures.CuentaHash, new MatchFilter(), default);

        leidas.Should().HaveCount(8);
        foreach (var original in originales)
        {
            var leida = leidas.Single(p => p.Id == original.Id);
            (leida.Queue, leida.Patch, leida.StartedAt, leida.Duration, leida.IsRemake, leida.HasTimeline)
                .Should().Be((original.Queue, original.Patch, original.StartedAt, original.Duration, original.IsRemake, original.HasTimeline));
            foreach (var participante in original.Participants)
            {
                var guardado = leida.Participants.Single(p => p.ParticipantId == participante.ParticipantId);
                (guardado.PuuidHash, guardado.Team, guardado.Role, guardado.ChampionId, guardado.Win)
                    .Should().Be((participante.PuuidHash, participante.Team, participante.Role, participante.ChampionId, participante.Win));
                guardado.Stats.Should().Be(participante.Stats);
                guardado.Timeline.Should().Be(participante.Timeline);
            }
        }

        new Segmenter(SampleThresholds.Default).Segment(leidas, RiotFixtures.CuentaHash, (_, _) => null).NetWins.Should().Be(3);
    }

    [Fact]
    public async Task El_payload_crudo_queda_en_jsonb_y_las_partidas_no_lo_referencian()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var partida = MatchBuilder.Nueva().Build();
        await using (var contexto = bd.NuevoContexto())
        {
            new MatchRepository(contexto).Add(partida, """{"metadata":{"matchId":"x"}}""", null, Ahora);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var crudo = await lectura.RawMatchPayloads.SingleAsync(r => r.MatchId == partida.Id.Value);
        var idDesdeJsonb = await lectura.Database
            .SqlQuery<string>($"SELECT match_json -> 'metadata' ->> 'matchId' AS \"Value\" FROM raw_match_payloads")
            .SingleAsync();

        (crudo.TimelineJson, crudo.DownloadedAt).Should().Be((null, Ahora));
        idDesdeJsonb.Should().Be("x");
        typeof(MatchRecord).GetProperties().Should().NotContain(p => p.PropertyType == typeof(RawMatchPayload));
    }

    [Fact]
    public async Task Filtra_las_partidas_por_cola_y_periodo_e_ignora_las_de_otras_cuentas()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var ajena = MatchBuilder.Nueva().ConCuenta(Role.Mid, ajuste: p => p.ConHash(PuuidHash.From(new Puuid(new string('z', Puuid.Length)))))
            .Build();
        await using (var contexto = bd.NuevoContexto())
        {
            var repositorio = new MatchRepository(contexto);
            foreach (var (cola, dias) in new[] { (Queue.Solo, 0), (Queue.Flex, 1), (Queue.Solo, 5), (Queue.Solo, 40) })
            {
                repositorio.Add(MatchBuilder.Nueva().EnCola(cola).Empezada(Ahora.AddDays(-dias)).Build(), "{}", null, Ahora);
            }

            repositorio.Add(ajena, "{}", null, Ahora);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var repo = new MatchRepository(lectura);

        (await repo.GetForAccountAsync(MatchBuilder.CuentaHash, new MatchFilter(), default)).Should().HaveCount(4);
        (await repo.GetForAccountAsync(MatchBuilder.CuentaHash, new MatchFilter(Queue.Solo, Ahora.AddDays(-30), Ahora), default))
            .Should().ContainSingle("el To es excluyente y la de hace 40 días queda afuera")
            .Which.StartedAt.Should().Be(Ahora.AddDays(-5));
    }

    [Fact]
    public async Task Informa_que_partidas_ya_existen_y_la_ultima_de_la_cuenta()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        var vieja = MatchBuilder.Nueva().Empezada(Ahora.AddDays(-10)).Build();
        var nueva = MatchBuilder.Nueva().Empezada(Ahora.AddDays(-1)).Build();
        await using (var contexto = bd.NuevoContexto())
        {
            var repositorio = new MatchRepository(contexto);
            repositorio.Add(vieja, "{}", null, Ahora);
            repositorio.Add(nueva, "{}", null, Ahora);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var repo = new MatchRepository(lectura);

        (await repo.GetExistingIdsAsync([vieja.Id, new MatchId("LA2_1")], default)).Should().BeEquivalentTo([vieja.Id]);
        (await repo.GetExistingIdsAsync([], default)).Should().BeEmpty();
        (await repo.GetLatestStartForAccountAsync(MatchBuilder.CuentaHash, default)).Should().Be(Ahora.AddDays(-1));
        (await repo.GetLatestStartForAccountAsync(PuuidHash.From(new Puuid(new string('z', Puuid.Length))), default)).Should().BeNull();
    }

    [Fact]
    public async Task Actualiza_el_catalogo_y_resuelve_la_clase_segun_el_rol()
    {
        var bd = await BaseDeDatosDePrueba.CrearAsync(postgres);
        await using (var contexto = bd.NuevoContexto())
        {
            await new ChampionRepository(contexto).UpsertAsync(
                [new Champion(63, "Brand", "Brand", ["Mage"], "Brand.png"), new Champion(222, "Jinx", "Jinx", ["Marksman"], "Jinx.png")],
                "16.22.1",
                default);
            await Guardar(contexto);
        }

        await using (var contexto = bd.NuevoContexto())
        {
            await new ChampionRepository(contexto).UpsertAsync(
                [new Champion(63, "Brand", "Brand", ["Mage"], "Brand-nuevo.png")], "16.23.1", default);
            await Guardar(contexto);
        }

        await using var lectura = bd.NuevoContexto();
        var catalogo = await new ChampionRepository(lectura).GetClassCatalogAsync(default);
        var brand = await lectura.Champions.SingleAsync(c => c.Id == 63);

        (brand.Version, brand.ImageUrl).Should().Be(("16.23.1", "Brand-nuevo.png"));
        catalogo.ClassOf(63, Role.Mid).Should().Be(ChampionClass.Mage);
        catalogo.ClassOf(63, Role.Support).Should().Be(ChampionClass.Support, "override sembrado para Brand en soporte");
        catalogo.ClassOf(222, Role.Bottom).Should().Be(ChampionClass.Marksman);
    }

    private static string PayloadCrudo(string carpeta, MatchId id) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", carpeta, $"{id.Value}.json"));
}
