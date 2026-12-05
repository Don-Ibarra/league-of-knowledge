using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Sync;

namespace LeagueOfKnowledge.Domain.Tests.Sync;

public class SyncJobTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Cuenta = Guid.NewGuid();

    private static SyncJob Pendiente() => SyncJob.Create(Cuenta, SyncMode.Initial, Ahora);

    private static SyncJob Corriendo(int descubiertas = 10)
    {
        var job = Pendiente();
        job.Start(Ahora);
        job.RegisterDiscovered(descubiertas);
        return job;
    }

    [Fact]
    public void Nace_pendiente_con_contadores_en_cero()
    {
        var job = Pendiente();

        job.Id.Should().NotBeEmpty();
        job.AccountId.Should().Be(Cuenta);
        job.Status.Should().Be(SyncStatus.Pending);
        (job.Discovered, job.Downloaded, job.FailedMatches).Should().Be((0, 0, 0));
        job.StartedAt.Should().BeNull();
        job.FinishedAt.Should().BeNull();
    }

    [Fact]
    public void Start_pasa_de_Pending_a_Running_y_registra_el_inicio()
    {
        var job = Pendiente();

        job.Start(Ahora.AddSeconds(5));

        job.Status.Should().Be(SyncStatus.Running);
        job.StartedAt.Should().Be(Ahora.AddSeconds(5));
    }

    [Fact]
    public void No_se_puede_iniciar_un_job_que_ya_esta_corriendo()
    {
        var job = Corriendo();

        var accion = () => job.Start(Ahora);

        accion.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void No_se_puede_completar_un_job_que_no_esta_corriendo()
    {
        var accion = () => Pendiente().Complete(Ahora);

        accion.Should().Throw<InvalidStateTransitionException>().Which.Code.Should().Be("SyncJob.TransicionInvalida");
    }

    [Fact]
    public void Completar_registra_el_fin_y_es_un_estado_terminal()
    {
        var job = Corriendo();

        job.Complete(Ahora.AddMinutes(20));

        job.Status.Should().Be(SyncStatus.Completed);
        job.FinishedAt.Should().Be(Ahora.AddMinutes(20));
        job.IsActive.Should().BeFalse();
        ((Action)(() => job.Start(Ahora))).Should().Throw<InvalidStateTransitionException>();
        ((Action)(() => job.Fail("x", Ahora))).Should().Throw<InvalidStateTransitionException>();
        ((Action)(() => job.RegisterDownloaded())).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Puede_fallar_desde_Pending_o_Running_con_un_motivo()
    {
        var pendiente = Pendiente();
        var corriendo = Corriendo();

        pendiente.Fail("clave de Riot inválida o vencida", Ahora);
        corriendo.Fail("clave de Riot inválida o vencida", Ahora);

        pendiente.Status.Should().Be(SyncStatus.Failed);
        corriendo.FailureReason.Should().Be("clave de Riot inválida o vencida");
        corriendo.FinishedAt.Should().Be(Ahora);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Fallar_requiere_un_motivo_legible(string motivo)
    {
        var accion = () => Corriendo().Fail(motivo, Ahora);

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Acumula_partidas_descubiertas_descargadas_y_con_error()
    {
        var job = Corriendo(descubiertas: 3);
        job.RegisterDiscovered(2);

        job.RegisterDownloaded();
        job.RegisterDownloaded();
        job.RegisterFailure();

        (job.Discovered, job.Downloaded, job.FailedMatches, job.Remaining).Should().Be((5, 2, 1, 2));
    }

    [Fact]
    public void Los_contadores_no_pueden_ser_negativos()
    {
        var accion = () => Corriendo().RegisterDiscovered(-1);

        accion.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void No_se_procesan_mas_partidas_que_las_descubiertas()
    {
        var job = Corriendo(descubiertas: 1);
        job.RegisterDownloaded();

        ((Action)(() => job.RegisterDownloaded())).Should().Throw<InvalidStateTransitionException>();
        ((Action)(() => job.RegisterFailure())).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Solo_registra_progreso_mientras_esta_corriendo()
    {
        var accion = () => Pendiente().RegisterDiscovered(5);

        accion.Should().Throw<InvalidStateTransitionException>();
    }

    [Theory]
    [InlineData(SyncStatus.Pending, true)]
    [InlineData(SyncStatus.Running, true)]
    public void Un_job_pendiente_o_corriendo_esta_activo(SyncStatus estado, bool activo)
    {
        var job = estado == SyncStatus.Pending ? Pendiente() : Corriendo();

        job.IsActive.Should().Be(activo);
    }
}
