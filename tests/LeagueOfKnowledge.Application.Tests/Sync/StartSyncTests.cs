using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Application.Sync;
using LeagueOfKnowledge.Application.Tests.Soporte;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Sync;

namespace LeagueOfKnowledge.Application.Tests.Sync;

public class StartSyncTests
{
    private readonly IAccountRepository _cuentas = Substitute.For<IAccountRepository>();
    private readonly ISyncJobRepository _jobs = Substitute.For<ISyncJobRepository>();
    private readonly ISyncQueue _cola = Substitute.For<ISyncQueue>();
    private readonly IUnitOfWork _unidad = Substitute.For<IUnitOfWork>();
    private readonly TrackedAccount _cuenta = Escenario.Cuenta();

    public StartSyncTests()
    {
        _cuentas.GetAsync(_cuenta.Id, Arg.Any<CancellationToken>()).Returns(_cuenta);
    }

    private StartSyncHandler Handler() => new(_cuentas, _jobs, _cola, _unidad, Escenario.Reloj());

    [Fact]
    public async Task Crea_un_job_pendiente_lo_guarda_y_despues_lo_encola()
    {
        SyncJob? creado = null;
        _jobs.Add(Arg.Do<SyncJob>(j => creado = j));

        var resultado = await Handler().Handle(new StartSyncCommand(_cuenta.Id, SyncMode.Initial), CancellationToken.None);

        creado.Should().NotBeNull();
        creado!.Status.Should().Be(SyncStatus.Pending);
        creado.AccountId.Should().Be(_cuenta.Id);
        creado.CreatedAt.Should().Be(Escenario.Ahora);
        resultado.SyncJobId.Should().Be(creado.Id);
        Received.InOrder(() =>
        {
            _unidad.SaveChangesAsync(Arg.Any<CancellationToken>());
            _cola.EnqueueAsync(creado.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Respeta_el_modo_pedido()
    {
        SyncJob? creado = null;
        _jobs.Add(Arg.Do<SyncJob>(j => creado = j));

        await Handler().Handle(new StartSyncCommand(_cuenta.Id, SyncMode.Incremental), CancellationToken.None);

        creado!.Mode.Should().Be(SyncMode.Incremental);
    }

    [Fact]
    public async Task Una_cuenta_inexistente_es_NotFound()
    {
        var accion = () => Handler().Handle(new StartSyncCommand(Guid.NewGuid(), SyncMode.Initial), CancellationToken.None);

        await accion.Should().ThrowAsync<NotFoundException>();
        await _cola.DidNotReceiveWithAnyArgs().EnqueueAsync(default, default);
    }

    [Fact]
    public async Task Rechaza_con_conflicto_si_ya_hay_un_job_activo_y_lo_informa()
    {
        var activo = SyncJob.Create(_cuenta.Id, SyncMode.Initial, Escenario.Ahora.AddMinutes(-5));
        _jobs.GetActiveForAccountAsync(_cuenta.Id, Arg.Any<CancellationToken>()).Returns(activo);

        var accion = () => Handler().Handle(new StartSyncCommand(_cuenta.Id, SyncMode.Initial), CancellationToken.None);

        (await accion.Should().ThrowAsync<SyncAlreadyRunningException>()).Which.ActiveSyncJobId.Should().Be(activo.Id);
        _jobs.DidNotReceive().Add(Arg.Any<SyncJob>());
        await _cola.DidNotReceiveWithAnyArgs().EnqueueAsync(default, default);
    }

    [Fact]
    public void El_validador_rechaza_modos_fuera_del_enum_y_cuentas_vacias()
    {
        var resultado = new StartSyncValidator().Validate(new StartSyncCommand(Guid.Empty, (SyncMode)7));

        resultado.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(
            nameof(StartSyncCommand.AccountId), nameof(StartSyncCommand.Mode));
    }
}
