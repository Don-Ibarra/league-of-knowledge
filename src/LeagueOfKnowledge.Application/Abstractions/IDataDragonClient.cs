namespace LeagueOfKnowledge.Application.Abstractions;

public sealed record DataDragonChampion(int Id, string Key, string Name, IReadOnlyList<string> Tags, string ImageUrl);

/// <summary>Catálogo público de Data Dragon (RF-15): versión vigente y campeones en es_AR.</summary>
public interface IDataDragonClient
{
    Task<string> GetLatestVersionAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<DataDragonChampion>> GetChampionsAsync(string version, CancellationToken cancellationToken);
}
