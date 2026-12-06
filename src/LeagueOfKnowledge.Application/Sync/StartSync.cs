using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Sync;
using MediatR;

namespace LeagueOfKnowledge.Application.Sync;

/// <summary>RF-02 / RF-05: pide una sincronización. Responde enseguida; la descarga corre en segundo plano.</summary>
public sealed record StartSyncCommand(Guid AccountId, SyncMode Mode) : IRequest<StartSyncResult>;

public sealed record StartSyncResult(Guid AccountId, Guid SyncJobId);

public sealed class StartSyncValidator : AbstractValidator<StartSyncCommand>
{
    public StartSyncValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Mode).IsInEnum();
    }
}

public sealed class StartSyncHandler(
    IAccountRepository accounts,
    ISyncJobRepository jobs,
    ISyncQueue queue,
    IUnitOfWork unitOfWork,
    IClock clock) : IRequestHandler<StartSyncCommand, StartSyncResult>
{
    public async Task<StartSyncResult> Handle(StartSyncCommand request, CancellationToken cancellationToken)
    {
        _ = await accounts.GetAsync(request.AccountId, cancellationToken)
            ?? throw new NotFoundException("la cuenta", request.AccountId);

        if (await jobs.GetActiveForAccountAsync(request.AccountId, cancellationToken) is { } active)
        {
            throw new SyncAlreadyRunningException(request.AccountId, active.Id);
        }

        var job = SyncJob.Create(request.AccountId, request.Mode, clock.UtcNow);
        jobs.Add(job);

        // Primero se guarda y después se encola: el worker tiene que encontrar el job en la base.
        // Si encolar falla, el job queda Pending y se re-encola al reiniciar (ADR-005).
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await queue.EnqueueAsync(job.Id, cancellationToken);

        return new StartSyncResult(request.AccountId, job.Id);
    }
}
