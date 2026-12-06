using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

internal sealed class MatchRepository(LeagueOfKnowledgeDbContext context) : IMatchRepository
{
    public async Task<IReadOnlyList<Match>> GetForAccountAsync(PuuidHash account, MatchFilter filter, CancellationToken cancellationToken)
    {
        var query = OfAccount(account);
        if (filter.Queue is { } queue)
        {
            query = query.Where(m => m.Queue == (int)queue);
        }

        if (filter.From is { } from)
        {
            query = query.Where(m => m.StartedAt >= from);
        }

        if (filter.To is { } to)
        {
            query = query.Where(m => m.StartedAt < to);
        }

        // Sin tracking: las partidas no cambian. RawMatchPayload no tiene navegación, así que el jsonb nunca viene.
        var records = await query
            .Include(m => m.Participants)
            .AsNoTracking()
            .AsSplitQuery()
            .OrderBy(m => m.StartedAt)
            .ToListAsync(cancellationToken);

        return records.Select(MatchRecordMapper.ToDomain).ToList();
    }

    public async Task<IReadOnlySet<MatchId>> GetExistingIdsAsync(IReadOnlyCollection<MatchId> matchIds, CancellationToken cancellationToken)
    {
        if (matchIds.Count == 0)
        {
            return new HashSet<MatchId>();
        }

        var values = matchIds.Select(id => id.Value).ToList();
        var existing = await context.Matches
            .Where(m => values.Contains(m.MatchId))
            .Select(m => m.MatchId)
            .ToListAsync(cancellationToken);

        return existing.Select(id => new MatchId(id)).ToHashSet();
    }

    public Task<DateTimeOffset?> GetLatestStartForAccountAsync(PuuidHash account, CancellationToken cancellationToken) =>
        OfAccount(account).MaxAsync(m => (DateTimeOffset?)m.StartedAt, cancellationToken);

    public void Add(Match match, string matchJson, string? timelineJson, DateTimeOffset downloadedAt)
    {
        context.Matches.Add(MatchRecordMapper.ToRecord(match));
        context.RawMatchPayloads.Add(new RawMatchPayload
        {
            MatchId = match.Id.Value,
            MatchJson = matchJson,
            TimelineJson = timelineJson,
            DownloadedAt = downloadedAt,
        });
    }

    private IQueryable<MatchRecord> OfAccount(PuuidHash account) =>
        context.Matches.Where(m => m.Participants.Any(p => p.PuuidHash == account.Value));
}
