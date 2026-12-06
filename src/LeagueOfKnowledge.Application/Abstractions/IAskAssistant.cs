namespace LeagueOfKnowledge.Application.Abstractions;

/// <summary>Respuesta del asistente y las herramientas que realmente se ejecutaron (no las que el modelo propuso).</summary>
public sealed record AskAnswer(string Text, IReadOnlyList<string> ToolsUsed);

/// <summary>
/// Asistente que responde preguntas sobre una cuenta con herramientas de solo lectura (RF-14, ADR-004).
/// La cuenta la fija el servidor: el modelo nunca recibe ni elige el <c>accountId</c>.
/// </summary>
public interface IAskAssistant
{
    /// <exception cref="AssistantUnavailableException">El proveedor de IA no está configurado o falló.</exception>
    Task<AskAnswer> AskAsync(Guid accountId, string question, CancellationToken cancellationToken);
}

/// <summary>Sin proveedor de IA o con el proveedor caído (RF-14 CA6): la Api responde <c>503</c>.</summary>
public sealed class AssistantUnavailableException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>Auditoría de <c>/ask</c> (tabla <c>ask_logs</c>, §10.3): sin la respuesta del modelo ni datos de Riot.</summary>
public sealed record AskLogEntry(Guid Id, Guid AccountId, string Question, IReadOnlyList<string> ToolsUsed, int LatencyMs, DateTimeOffset CreatedAt);

public interface IAskLogRepository
{
    void Add(AskLogEntry entry);
}
