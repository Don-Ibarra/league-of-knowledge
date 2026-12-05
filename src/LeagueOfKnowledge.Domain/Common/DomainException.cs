namespace LeagueOfKnowledge.Domain.Common;

/// <summary>
/// Violación de una regla o invariante del dominio.
/// <see cref="Code"/> es estable y la Api lo usa como clave para localizar el mensaje.
/// </summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
