using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

internal sealed class AccountRepository(LeagueOfKnowledgeDbContext context) : IAccountRepository
{
    public Task<TrackedAccount?> GetAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Accounts.FirstOrDefaultAsync(a => a.Id == accountId, cancellationToken);

    public Task<TrackedAccount?> FindByPuuidAsync(Puuid puuid, CancellationToken cancellationToken) =>
        context.Accounts.FirstOrDefaultAsync(a => a.Puuid == puuid, cancellationToken);

    public void Add(TrackedAccount account) => context.Accounts.Add(account);
}
