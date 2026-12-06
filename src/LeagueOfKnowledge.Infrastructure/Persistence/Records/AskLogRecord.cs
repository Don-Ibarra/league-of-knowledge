namespace LeagueOfKnowledge.Infrastructure.Persistence.Records;

/// <summary>Fila de <c>ask_logs</c> (§10.3): pregunta, herramientas ejecutadas y latencia; sin la respuesta del modelo.</summary>
public sealed class AskLogRecord
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string Question { get; set; } = string.Empty;

    public string[] ToolsUsed { get; set; } = [];

    public int LatencyMs { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
