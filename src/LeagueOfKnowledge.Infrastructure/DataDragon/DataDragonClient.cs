using System.Text.Json;
using System.Text.RegularExpressions;
using LeagueOfKnowledge.Application.Abstractions;
using Microsoft.Extensions.Options;
using Polly.Timeout;

namespace LeagueOfKnowledge.Infrastructure.DataDragon;

public sealed class DataDragonOptions
{
    public const string SectionName = "DataDragon";

    /// <summary>Host fijo por configuración (OWASP API7); los tests lo apuntan a un doble.</summary>
    public Uri BaseUrl { get; set; } = new("https://ddragon.leagueoflegends.com");

    public string Locale { get; set; } = "es_AR";
}

/// <summary>Catálogo público de Data Dragon (RF-15 CA1): <c>versions.json</c> y <c>champion.json</c> en es_AR.</summary>
internal sealed partial class DataDragonClient(HttpClient httpClient, IOptions<DataDragonOptions> options) : IDataDragonClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private DataDragonOptions Options => options.Value;

    public async Task<string> GetLatestVersionAsync(CancellationToken cancellationToken)
    {
        var versions = await GetAsync<string[]>(new Uri(Options.BaseUrl, "/api/versions.json"), cancellationToken);
        return versions.FirstOrDefault(v => VersionFormat().IsMatch(v))
            ?? throw new RiotGatewayException(RiotFailure.Unavailable, "Data Dragon no devolvió ninguna versión válida.");
    }

    public async Task<IReadOnlyList<DataDragonChampion>> GetChampionsAsync(string version, CancellationToken cancellationToken)
    {
        // La versión termina en la URL: se acepta solo con el formato de Data Dragon, nunca texto libre.
        if (!VersionFormat().IsMatch(version))
        {
            throw new ArgumentException("Versión de Data Dragon inválida.", nameof(version));
        }

        var catalog = await GetAsync<ChampionCatalogResponse>(
            new Uri(Options.BaseUrl, $"/cdn/{version}/data/{Options.Locale}/champion.json"), cancellationToken);

        return catalog.Data.Values
            .Select(c => new DataDragonChampion(
                int.Parse(c.Key, System.Globalization.CultureInfo.InvariantCulture),
                c.Id,
                c.Name,
                c.Tags,
                new Uri(Options.BaseUrl, $"/cdn/{version}/img/champion/{Uri.EscapeDataString(c.Image.Full)}").ToString()))
            .OrderBy(c => c.Id)
            .ToList();
    }

    // Data Dragon es el CDN de Riot: sus fallas se informan igual que las de la API (502 en la Api).
    private async Task<T> GetAsync<T>(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(uri, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<T>(stream, Json, cancellationToken)
                ?? throw new InvalidDataException("cuerpo vacío");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidDataException or TimeoutRejectedException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new RiotGatewayException(RiotFailure.Unavailable, $"Data Dragon no respondió bien en {uri.AbsolutePath}.", exception);
        }
    }

    [GeneratedRegex(@"^\d{1,3}\.\d{1,3}\.\d{1,3}$")]
    private static partial Regex VersionFormat();

    // En champion.json, `key` es el id numérico que usa Match-V5 y `id` el nombre técnico ("MonkeyKing").
    private sealed record ChampionCatalogResponse(IReadOnlyDictionary<string, ChampionResponse> Data);

    private sealed record ChampionResponse(string Id, string Key, string Name, IReadOnlyList<string> Tags, ImageResponse Image);

    private sealed record ImageResponse(string Full);
}
