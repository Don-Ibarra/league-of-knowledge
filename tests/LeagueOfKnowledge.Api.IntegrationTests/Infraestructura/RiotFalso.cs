using System.Text.Json;
using LeagueOfKnowledge.Domain.Tests.Fixtures;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

/// <summary>
/// Doble de Riot y Data Dragon con WireMock: un solo host sirve los endpoints regionales y de plataforma.
/// <see cref="ServirFixtures"/> publica las 8 partidas reales de <c>tests/fixtures/</c> como historial de la cuenta.
/// </summary>
public sealed class RiotFalso : IDisposable
{
    public const string Clave = "clave-de-prueba";
    public const string GameName = "DON IBARRA";
    public const string TagLine = "TAXI";

    public RiotFalso() => Servidor = WireMockServer.Start();

    public WireMockServer Servidor { get; }

    public Uri Url => new(Servidor.Url!);

    public static string Fixture(string carpeta, string matchId) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", carpeta, $"{matchId}.json"));

    public RiotFalso ServirFixtures()
    {
        Json(
            "/riot/account/v1/accounts/by-riot-id/*/TAXI",
            new { puuid = RiotFixtures.CuentaPuuid.Value, gameName = GameName, tagLine = TagLine });

        var esperados = RiotFixtures.Esperados().ToList();
        foreach (var cola in new[] { 420, 440 })
        {
            Servidor.Given(Request.Create()
                    .WithPath(new WildcardMatcher("/lol/match/v5/matches/by-puuid/*/ids"))
                    .WithParam("queue", cola.ToString())
                    .WithParam("start", "0")
                    .UsingGet())
                .RespondWith(Ok(JsonSerializer.Serialize(esperados.Where(e => e.QueueId == cola).Select(e => e.MatchId))));
        }

        foreach (var esperado in esperados)
        {
            Servidor.Given(Request.Create().WithPath($"/lol/match/v5/matches/{esperado.MatchId}").UsingGet())
                .RespondWith(Ok(Fixture("matches", esperado.MatchId)));
            Servidor.Given(Request.Create().WithPath($"/lol/match/v5/matches/{esperado.MatchId}/timeline").UsingGet())
                .RespondWith(Ok(Fixture("timelines", esperado.MatchId)));
        }

        Json("/lol/league/v4/entries/by-puuid/*", new[]
        {
            new { queueType = "RANKED_FLEX_SR", tier = "EMERALD", rank = "III", leaguePoints = 42, wins = 60, losses = 51 },
        });

        return this;
    }

    public void Json(string ruta, object cuerpo, int status = 200) =>
        Servidor.Given(Request.Create().WithPath(new WildcardMatcher(ruta)).UsingGet())
            .RespondWith(Ok(JsonSerializer.Serialize(cuerpo)).WithStatusCode(status));

    public static IResponseBuilder Ok(string cuerpo) =>
        Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(cuerpo);

    public void Dispose() => Servidor.Stop();
}
