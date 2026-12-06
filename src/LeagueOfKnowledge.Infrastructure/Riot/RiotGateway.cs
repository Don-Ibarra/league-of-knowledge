using System.Globalization;
using System.Net;
using System.Text.Json;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Domain.Matches;
using Microsoft.Extensions.Options;
using Polly.Timeout;

namespace LeagueOfKnowledge.Infrastructure.Riot;

/// <summary>
/// Account-V1, Match-V5 y League-V4 (§10.1). El rate limit, los reintentos y el <c>User-Agent</c> los ponen los
/// handlers del <see cref="HttpClient"/>; acá se arman las URLs y se traducen las fallas a <see cref="RiotGatewayException"/>.
/// La clave nunca aparece en mensajes ni logs.
/// </summary>
internal sealed class RiotGateway(HttpClient httpClient, IOptions<RiotOptions> options) : IRiotGateway
{
    private const string RankedSoloQueueType = "RANKED_SOLO_5x5";
    private const string RankedFlexQueueType = "RANKED_FLEX_SR";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private RiotOptions Options => options.Value;

    public async Task<RiotAccount?> FindAccountAsync(RiotId riotId, CancellationToken cancellationToken)
    {
        var uri = Regional(
            $"/riot/account/v1/accounts/by-riot-id/{Uri.EscapeDataString(riotId.GameName)}/{Uri.EscapeDataString(riotId.TagLine)}");
        var account = await GetAsync<AccountResponse>(uri, notFoundIsNull: true, cancellationToken);
        if (account is null)
        {
            return null;
        }

        try
        {
            return new RiotAccount(new Puuid(account.Puuid), new RiotId(account.GameName, account.TagLine));
        }
        catch (DomainValidationException exception)
        {
            throw new RiotGatewayException(RiotFailure.Unavailable, "Account-V1 devolvió una cuenta inválida.", exception);
        }
    }

    public async Task<IReadOnlyList<MatchId>> GetRankedMatchIdsAsync(
        Puuid puuid, Queue queue, DateTimeOffset startTime, int start, int count, CancellationToken cancellationToken)
    {
        var query = string.Create(
            CultureInfo.InvariantCulture,
            $"queue={(int)queue}&startTime={startTime.ToUnixTimeSeconds()}&start={start}&count={count}");
        var uri = Regional($"/lol/match/v5/matches/by-puuid/{Uri.EscapeDataString(puuid.Value)}/ids?{query}");
        var ids = await GetAsync<string[]>(uri, notFoundIsNull: false, cancellationToken);
        return ids!.Select(id => new MatchId(id)).ToList();
    }

    public async Task<string> GetMatchJsonAsync(MatchId matchId, CancellationToken cancellationToken) =>
        (await GetRawAsync(Regional($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId.Value)}"), notFoundIsNull: false, cancellationToken))!;

    public Task<string?> GetTimelineJsonAsync(MatchId matchId, CancellationToken cancellationToken) =>
        GetRawAsync(Regional($"/lol/match/v5/matches/{Uri.EscapeDataString(matchId.Value)}/timeline"), notFoundIsNull: true, cancellationToken);

    public async Task<IReadOnlyList<RankEntry>> GetRankEntriesAsync(Puuid puuid, Platform platform, CancellationToken cancellationToken)
    {
        var uri = new Uri(Options.PlatformBase(platform), $"/lol/league/v4/entries/by-puuid/{Uri.EscapeDataString(puuid.Value)}");
        var entries = await GetAsync<LeagueEntryResponse[]>(uri, notFoundIsNull: false, cancellationToken);
        return entries!.Select(ToRankEntry).OfType<RankEntry>().ToList();
    }

    // Solo las colas ranked de Grieta que analiza la app; las demás (Arena, TFT) se ignoran.
    private static RankEntry? ToRankEntry(LeagueEntryResponse entry)
    {
        Queue? queue = entry.QueueType switch
        {
            RankedSoloQueueType => Queue.Solo,
            RankedFlexQueueType => Queue.Flex,
            _ => null,
        };
        if (queue is null || !Enum.TryParse<Tier>(entry.Tier, ignoreCase: true, out var tier))
        {
            return null;
        }

        // Riot manda "I" también para Maestro o superior, que en el dominio no tienen división.
        if (tier >= Tier.Master)
        {
            return new RankEntry(queue.Value, tier, null, entry.LeaguePoints, entry.Wins, entry.Losses);
        }

        return Enum.TryParse<Division>(entry.Rank, ignoreCase: false, out var division) && Enum.IsDefined(division)
            ? new RankEntry(queue.Value, tier, division, entry.LeaguePoints, entry.Wins, entry.Losses)
            : null;
    }

    private Uri Regional(string pathAndQuery) => new(Options.RegionalBase, pathAndQuery);

    private async Task<T?> GetAsync<T>(Uri uri, bool notFoundIsNull, CancellationToken cancellationToken)
        where T : class
    {
        var body = await GetRawAsync(uri, notFoundIsNull, cancellationToken);
        if (body is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(body, Json)
                ?? throw new RiotGatewayException(RiotFailure.Unavailable, $"Riot devolvió un cuerpo vacío en {uri.AbsolutePath}.");
        }
        catch (JsonException exception)
        {
            throw new RiotGatewayException(RiotFailure.Unavailable, $"Riot devolvió un JSON inesperado en {uri.AbsolutePath}.", exception);
        }
    }

    private async Task<string?> GetRawAsync(Uri uri, bool notFoundIsNull, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Add("X-Riot-Token", Options.ApiKey);
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return body;
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return notFoundIsNull
                    ? null
                    : throw new RiotGatewayException(RiotFailure.NotFound, $"Riot no encontró {uri.AbsolutePath}.");
            }

            throw Translate(response.StatusCode, body, uri);
        }
        catch (Exception exception) when (IsTransient(exception) && !cancellationToken.IsCancellationRequested)
        {
            throw new RiotGatewayException(RiotFailure.Unavailable, $"Riot no respondió a tiempo en {uri.AbsolutePath}.", exception);
        }
    }

    private static RiotGatewayException Translate(HttpStatusCode status, string body, Uri uri) => status switch
    {
        // Cloudflare corta antes de llegar a Riot y responde texto plano, no el JSON de error de Riot.
        HttpStatusCode.Forbidden when !IsRiotError(body) => new RiotGatewayException(
            RiotFailure.ClientMisconfigured, $"Cloudflare rechazó el pedido a {uri.Host} (revisar el User-Agent)."),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new RiotGatewayException(
            RiotFailure.InvalidApiKey, "La clave de Riot es inválida o está vencida."),
        _ => new RiotGatewayException(
            RiotFailure.Unavailable, $"Riot respondió {(int)status} en {uri.AbsolutePath}."),
    };

    private static bool IsRiotError(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("status", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsTransient(Exception exception) =>
        exception is HttpRequestException or TimeoutRejectedException or TaskCanceledException;

    private sealed record AccountResponse(string Puuid, string GameName, string TagLine);

    private sealed record LeagueEntryResponse(string QueueType, string Tier, string? Rank, int LeaguePoints, int Wins, int Losses);
}
