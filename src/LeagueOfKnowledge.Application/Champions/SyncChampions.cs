using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Champions;
using LeagueOfKnowledge.Domain.Common;
using MediatR;

namespace LeagueOfKnowledge.Application.Champions;

/// <summary>RF-15: actualiza el catálogo de campeones desde la versión vigente de Data Dragon.</summary>
public sealed record SyncChampionsCommand : IRequest<SyncChampionsResult>;

/// <summary><see cref="Skipped"/>: campeones cuyo primer tag no es una clase conocida y no tienen override general.</summary>
public sealed record SyncChampionsResult(string Version, int Saved, IReadOnlyList<string> Skipped);

public sealed class SyncChampionsHandler(
    IDataDragonClient dataDragon,
    IChampionRepository champions,
    IUnitOfWork unitOfWork,
    IReportCache reportCache) : IRequestHandler<SyncChampionsCommand, SyncChampionsResult>
{
    public async Task<SyncChampionsResult> Handle(SyncChampionsCommand request, CancellationToken cancellationToken)
    {
        var version = await dataDragon.GetLatestVersionAsync(cancellationToken);
        var fromDataDragon = await dataDragon.GetChampionsAsync(version, cancellationToken);

        // Los overrides por rol no van en la entidad: se aplican al analizar, con ChampionClassCatalog.
        var generalOverrides = (await champions.GetOverridesAsync(cancellationToken))
            .Where(o => o.Role is null)
            .ToDictionary(o => o.ChampionId, o => o.Class);

        var saved = new List<Champion>();
        var skipped = new List<string>();
        foreach (var champion in fromDataDragon)
        {
            try
            {
                ChampionClass? classOverride = generalOverrides.TryGetValue(champion.Id, out var forced) ? forced : null;
                saved.Add(new Champion(champion.Id, champion.Key, champion.Name, champion.Tags, champion.ImageUrl, classOverride));
            }
            catch (DomainValidationException)
            {
                skipped.Add(champion.Name);
            }
        }

        await champions.UpsertAsync(saved, version, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // La clase de los campeones cambia la segmentación de todas las cuentas.
        reportCache.InvalidateAll();

        return new SyncChampionsResult(version, saved.Count, skipped);
    }
}
