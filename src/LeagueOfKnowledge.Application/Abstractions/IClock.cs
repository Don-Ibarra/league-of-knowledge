namespace LeagueOfKnowledge.Application.Abstractions;

/// <summary>Reloj del sistema. Los handlers no leen <c>DateTimeOffset.UtcNow</c> para poder testear fechas.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
