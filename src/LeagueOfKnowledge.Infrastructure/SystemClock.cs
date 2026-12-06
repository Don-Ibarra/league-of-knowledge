using LeagueOfKnowledge.Application.Abstractions;

namespace LeagueOfKnowledge.Infrastructure;

public sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
