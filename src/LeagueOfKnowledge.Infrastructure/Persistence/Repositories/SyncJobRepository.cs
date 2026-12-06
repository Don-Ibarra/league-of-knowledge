using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Sync;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

internal sealed class SyncJobRepository(LeagueOfKnowledgeDbContext context) : ISyncJobRepository
{
    public Task<SyncJob?> GetAsync(Guid syncJobId, CancellationToken cancellationToken) =>
        context.SyncJobs.FirstOrDefaultAsync(j => j.Id == syncJobId, cancellationToken);

    public Task<SyncJob?> GetActiveForAccountAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.SyncJobs.FirstOrDefaultAsync(
            j => j.AccountId == accountId && (j.Status == SyncStatus.Pending || j.Status == SyncStatus.Running),
            cancellationToken);

    public async Task<IReadOnlyList<SyncJob>> GetActiveAsync(CancellationToken cancellationToken) =>
        await context.SyncJobs
            .Where(j => j.Status == SyncStatus.Pending || j.Status == SyncStatus.Running)
            .OrderBy(j => j.CreatedAt)
            .ToListAsync(cancellationToken);

    public void Add(SyncJob syncJob) => context.SyncJobs.Add(syncJob);
}
