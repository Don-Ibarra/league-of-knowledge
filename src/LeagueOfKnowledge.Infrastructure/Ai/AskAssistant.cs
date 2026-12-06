using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Analysis;
using LeagueOfKnowledge.Application.Ask;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Matches;
using LeagueOfKnowledge.Infrastructure.Ai.Prompts;
using MediatR;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Infrastructure.Ai;

/// <summary>
/// <see cref="IAskAssistant"/> sobre <see cref="IChatClient"/> con tool calling (RF-14, ADR-004). Cada herramienta es un
/// wrapper de solo lectura sobre una query de Application, con la cuenta fijada acá: el modelo no la recibe ni la elige.
/// </summary>
internal sealed partial class AskAssistant(
    ChatClientProvider chatClients,
    ISender sender,
    IOptions<AiOptions> options,
    ILoggerFactory loggerFactory) : IAskAssistant
{
    public const string EmptyAnswer = "No pude armar una respuesta con los datos disponibles. Probá reformular la pregunta.";
    public const string ToolLimitReached = "Se alcanzó el límite de herramientas para esta pregunta. Respondé con lo que ya tenés.";

    private static readonly JsonSerializerOptions ToolJson = CreateToolJson();

    private readonly ILogger _logger = loggerFactory.CreateLogger<AskAssistant>();

    public async Task<AskAnswer> AskAsync(Guid accountId, string question, CancellationToken cancellationToken)
    {
        var inner = chatClients.Client ?? throw new AssistantUnavailableException("El proveedor de IA no está configurado.");

        // No se descarta: el cliente interno es compartido y el builder lo liberaría.
        var client = new ChatClientBuilder(inner)
            .UseFunctionInvocation(loggerFactory, f => f.MaximumIterationsPerRequest = AskTools.MaxCallsPerQuestion)
            .Build();
        var session = new ToolSession(accountId, sender);
        var chatOptions = new ChatOptions
        {
            Tools = session.Tools,
            ToolMode = ChatToolMode.Auto,
            Temperature = 0,
            MaxOutputTokens = options.Value.MaxOutputTokens,
        };

        ChatResponse response;
        try
        {
            response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.System, AskSystemPrompt.Text), new ChatMessage(ChatRole.User, question)],
                chatOptions,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogProviderFailed(_logger, exception);
            throw new AssistantUnavailableException("El proveedor de IA no respondió.", exception);
        }

        var text = response.Text.Trim();
        return new AskAnswer(text.Length == 0 ? EmptyAnswer : text, session.Executed);
    }

    private static JsonSerializerOptions CreateToolJson()
    {
        var json = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions);
        json.Converters.Add(new JsonStringEnumConverter());
        json.MakeReadOnly();
        return json;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló el proveedor de IA al responder /ask")]
    private static partial void LogProviderFailed(ILogger logger, Exception exception);

    /// <summary>Resultado de <c>get_champion_stats</c>: el pool de cada rol donde se jugó el campeón; vacío si no se jugó.</summary>
    private sealed record ChampionStats(string ChampionName, IReadOnlyList<ChampionPoolDto> ByRole);

    /// <summary>Las herramientas de una pregunta: cuenta fija, tope de llamadas y registro de lo que se ejecutó.</summary>
    private sealed class ToolSession
    {
        private readonly Guid _accountId;
        private readonly ISender _sender;
        private readonly List<string> _executed = [];
        private readonly Lock _lock = new();
        private int _calls;

        public ToolSession(Guid accountId, ISender sender)
        {
            _accountId = accountId;
            _sender = sender;
            Tools =
            [
                AIFunctionFactory.Create(AccountSummaryAsync, AskTools.AccountSummary,
                    "Resumen de la cuenta: partidas, victorias, derrotas, victorias netas, winrate con intervalo, rango actual, roles y los 3 insights principales.",
                    ToolJson),
                AIFunctionFactory.Create(RoleReportAsync, AskTools.RoleReport,
                    "Reporte de un rol: estadísticas, clases de campeón jugadas, comparación contra el rival de línea e insights.",
                    ToolJson),
                AIFunctionFactory.Create(ChampionPoolAsync, AskTools.ChampionPool,
                    "Pool de campeones de un rol: partidas, winrate con intervalo, victorias netas, oro al 15 contra el rival, " +
                    "clasificación (Fuerte, Debil, Neutral, SinEvidencia), tendencia e insights.",
                    ToolJson),
                AIFunctionFactory.Create(ChampionStatsAsync, AskTools.ChampionStats,
                    "Estadísticas de un campeón por nombre en cada rol donde se jugó, con su clasificación y tendencia.",
                    ToolJson),
                AIFunctionFactory.Create(MatchupsAsync, AskTools.Matchups,
                    "Rendimiento de un rol según la clase del rival de línea, campeones seguros para elegir temprano o que dependen del matchup, e insights.",
                    ToolJson),
                AIFunctionFactory.Create(NetWinsAsync, AskTools.NetWins,
                    "Curva semanal de victorias netas, opcionalmente filtrada por rol y período.",
                    ToolJson),
                AIFunctionFactory.Create(BreakPointsAsync, AskTools.BreakPoints,
                    "Hasta 3 puntos de quiebre de la curva de victorias netas, con lo que cambió antes y después de cada uno.",
                    ToolJson),
            ];
        }

        public IList<AITool> Tools { get; }

        public IReadOnlyList<string> Executed
        {
            get
            {
                lock (_lock)
                {
                    return [.. _executed];
                }
            }
        }

        private Task<object> AccountSummaryAsync(
            [Description("Cola: All (todas), Solo (Solo/Duo) o Flex. Por defecto All.")] QueueFilter? queue,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.AccountSummary, async () =>
                await _sender.Send(new GetAccountSummaryQuery(_accountId, new AnalysisFilter(queue ?? QueueFilter.All)), cancellationToken));

        private Task<object> RoleReportAsync(
            [Description("Rol: Top, Jungle, Mid, Bottom o Support.")] Role role,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.RoleReport, async () =>
                await _sender.Send(new GetRoleReportQuery(_accountId, role, AnalysisFilter.All), cancellationToken));

        private Task<object> ChampionPoolAsync(
            [Description("Rol: Top, Jungle, Mid, Bottom o Support.")] Role role,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.ChampionPool, async () =>
                await _sender.Send(new GetChampionPoolQuery(_accountId, role, AnalysisFilter.All), cancellationToken));

        private Task<object> ChampionStatsAsync(
            [Description("Nombre del campeón, por ejemplo Brand o Lee Sin.")] string championName,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.ChampionStats, async () =>
            {
                var byRole = new List<ChampionPoolDto>();
                foreach (var role in Enum.GetValues<Role>())
                {
                    var pool = await _sender.Send(new GetChampionPoolQuery(_accountId, role, AnalysisFilter.All, championName), cancellationToken);
                    if (pool.Champions.Count > 0)
                    {
                        byRole.Add(pool);
                    }
                }

                return new ChampionStats(championName, byRole);
            });

        private Task<object> MatchupsAsync(
            [Description("Rol: Top, Jungle, Mid, Bottom o Support.")] Role role,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.Matchups, async () =>
                await _sender.Send(new GetMatchupsQuery(_accountId, role, AnalysisFilter.All), cancellationToken));

        private Task<object> NetWinsAsync(
            [Description("Rol opcional: Top, Jungle, Mid, Bottom o Support.")] Role? role,
            [Description("Fecha desde, ISO 8601, opcional.")] DateTimeOffset? from,
            [Description("Fecha hasta (excluyente), ISO 8601, opcional.")] DateTimeOffset? to,
            CancellationToken cancellationToken) =>
            RunAsync(AskTools.NetWins, async () => await _sender.Send(
                new GetNetWinsCurveQuery(_accountId, new AnalysisFilter(QueueFilter.All, from, to), role, NetWinsGranularity.Week),
                cancellationToken));

        private Task<object> BreakPointsAsync(CancellationToken cancellationToken) =>
            RunAsync(AskTools.BreakPoints, async () =>
                await _sender.Send(new GetBreakPointsQuery(_accountId, AnalysisFilter.All), cancellationToken));

        // OWASP API4 (RF-14 CA5): pasada la quinta llamada, la herramienta no se ejecuta y el modelo recibe un aviso.
        private async Task<object> RunAsync(string name, Func<Task<object>> query)
        {
            if (Interlocked.Increment(ref _calls) > AskTools.MaxCallsPerQuestion)
            {
                return ToolLimitReached;
            }

            object result;
            try
            {
                result = await query();
            }
            catch (ValidationException)
            {
                return "Parámetros inválidos para esta herramienta.";
            }

            lock (_lock)
            {
                _executed.Add(name);
            }

            return result;
        }
    }
}
