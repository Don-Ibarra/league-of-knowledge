using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Sync;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Sync;

namespace LeagueOfKnowledge.Application.Tests.Sync;

public class GetSyncStatusTests
{
    private readonly ISyncJobRepository _jobs = Substitute.For<ISyncJobRepository>();
    private readonly Guid _cuenta = Guid.NewGuid();

    private SyncJob Job()
    {
        var job = SyncJob.Create(_cuenta, SyncMode.Initial, Escenario.Ahora.AddMinutes(-10));
        _jobs.GetAsync(job.Id, Arg.Any<CancellationToken>()).Returns(job);
        return job;
    }

    private Task<SyncStatusDto> Consultar(Guid cuenta, Guid job) =>
        new GetSyncStatusHandler(_jobs, Escenario.Reloj()).Handle(new GetSyncStatusQuery(cuenta, job), CancellationToken.None);

    [Fact]
    public async Task Devuelve_estado_y_contadores()
    {
        var job = Job();
        job.Start(Escenario.Ahora.AddMinutes(-4));
        job.RegisterDiscovered(10);
        job.RegisterDownloaded();
        job.RegisterFailure();

        var dto = await Consultar(_cuenta, job.Id);

        dto.Should().BeEquivalentTo(new
        {
            SyncJobId = job.Id, Status = SyncStatus.Running, Discovered = 10, Downloaded = 1, Failed = 1, Remaining = 8,
        });
    }

    [Fact]
    public async Task Un_job_fallido_incluye_su_motivo()
    {
        var job = Job();
        job.Fail("La clave de Riot es inválida o está vencida.", Escenario.Ahora);

        (await Consultar(_cuenta, job.Id)).FailureReason.Should().Be("La clave de Riot es inválida o está vencida.");
    }

    [Fact]
    public async Task Un_job_de_otra_cuenta_es_NotFound()
    {
        var job = Job();

        var accion = () => Consultar(Guid.NewGuid(), job.Id);

        await accion.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Un_job_inexistente_es_NotFound()
    {
        var accion = () => Consultar(_cuenta, Guid.NewGuid());

        await accion.Should().ThrowAsync<NotFoundException>();
    }
}

public class SyncEstimatorTests
{
    private static readonly DateTimeOffset Ahora = Escenario.Ahora;

    [Fact]
    public void Con_progreso_estima_con_el_ritmo_medido()
    {
        var job = SyncJob.Create(Guid.NewGuid(), SyncMode.Initial, Ahora);
        job.Start(Ahora.AddSeconds(-100));
        job.RegisterDiscovered(30);
        for (var i = 0; i < 10; i++)
        {
            job.RegisterDownloaded();
        }

        SyncEstimator.EstimateRemaining(job, Ahora).Should().Be(TimeSpan.FromSeconds(200));
    }

    [Fact]
    public void Sin_progreso_usa_el_ritmo_medido_en_el_spike_S04()
    {
        var job = SyncJob.Create(Guid.NewGuid(), SyncMode.Initial, Ahora);
        job.Start(Ahora);
        job.RegisterDiscovered(100);

        SyncEstimator.EstimateRemaining(job, Ahora).Should().Be(TimeSpan.FromSeconds(249.8));
    }

    [Fact]
    public void Sin_partidas_descubiertas_todavia_no_hay_estimacion()
    {
        SyncEstimator.EstimateRemaining(SyncJob.Create(Guid.NewGuid(), SyncMode.Initial, Ahora), Ahora).Should().BeNull();
    }

    [Fact]
    public void Un_job_terminado_no_tiene_tiempo_restante()
    {
        var job = SyncJob.Create(Guid.NewGuid(), SyncMode.Initial, Ahora);
        job.Fail("x", Ahora);

        SyncEstimator.EstimateRemaining(job, Ahora).Should().Be(TimeSpan.Zero);
    }
}
