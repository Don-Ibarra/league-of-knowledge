using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

internal sealed class ChampionRepository(LeagueOfKnowledgeDbContext context) : IChampionRepository
{
    public async Task<ChampionClassCatalog> GetClassCatalogAsync(CancellationToken cancellationToken)
    {
        var overrides = await GetOverridesAsync(cancellationToken);
        var general = overrides.Where(o => o.Role is null).ToDictionary(o => o.ChampionId, o => o.Class);
        var records = await context.Champions.AsNoTracking().ToListAsync(cancellationToken);

        var champions = records.Select(c => new Champion(
            c.Id, c.Key, c.Name, c.Tags, c.ImageUrl, general.TryGetValue(c.Id, out var forced) ? forced : null));
        return new ChampionClassCatalog(champions, overrides);
    }

    public async Task<IReadOnlyList<ChampionClassOverride>> GetOverridesAsync(CancellationToken cancellationToken)
    {
        var records = await context.ChampionClassOverrides.AsNoTracking().ToListAsync(cancellationToken);
        return records
            .Select(o => new ChampionClassOverride(
                o.ChampionId,
                o.Role is null ? null : Enum.Parse<Role>(o.Role),
                Enum.Parse<ChampionClass>(o.Class)))
            .ToList();
    }

    public async Task UpsertAsync(IReadOnlyList<Champion> champions, string version, CancellationToken cancellationToken)
    {
        var ids = champions.Select(c => c.Id).ToList();
        var existing = await context.Champions.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);

        foreach (var champion in champions)
        {
            if (existing.TryGetValue(champion.Id, out var record))
            {
                record.Key = champion.Key;
                record.Name = champion.Name;
                record.Tags = [.. champion.Tags];
                record.ImageUrl = champion.ImageUrl;
                record.Version = version;
            }
            else
            {
                context.Champions.Add(new ChampionRecord
                {
                    Id = champion.Id,
                    Key = champion.Key,
                    Name = champion.Name,
                    Tags = [.. champion.Tags],
                    ImageUrl = champion.ImageUrl,
                    Version = version,
                });
            }
        }
    }
}
