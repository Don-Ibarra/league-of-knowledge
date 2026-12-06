namespace LeagueOfKnowledge.Application.Common;

/// <summary>El recurso pedido no existe (la Api lo traduce a <c>404</c>).</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"No existe {resource} '{key}'.")
{
    public string Resource { get; } = resource;

    public object Key { get; } = key;
}

/// <summary>El pedido choca con el estado actual (la Api lo traduce a <c>409</c>).</summary>
public abstract class ConflictException(string code, string message) : Exception(message)
{
    /// <summary>Clave estable para localizar el mensaje en la Api.</summary>
    public string Code { get; } = code;
}

/// <summary>RF-02 CA6 / OWASP API6: ya hay una sincronización en curso para la cuenta.</summary>
public sealed class SyncAlreadyRunningException(Guid accountId, Guid activeSyncJobId)
    : ConflictException("Sync.EnCurso", $"La cuenta {accountId} ya tiene una sincronización en curso ({activeSyncJobId}).")
{
    public Guid AccountId { get; } = accountId;

    public Guid ActiveSyncJobId { get; } = activeSyncJobId;
}
