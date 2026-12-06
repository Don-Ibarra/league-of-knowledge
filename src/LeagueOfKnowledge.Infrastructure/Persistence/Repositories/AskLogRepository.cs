using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;

namespace LeagueOfKnowledge.Infrastructure.Persistence.Repositories;

internal sealed class AskLogRepository(LeagueOfKnowledgeDbContext context) : IAskLogRepository
{
    public void Add(AskLogEntry entry) => context.AskLogs.Add(new AskLogRecord
    {
        Id = entry.Id,
        AccountId = entry.AccountId,
        Question = entry.Question,
        ToolsUsed = [.. entry.ToolsUsed],
        LatencyMs = entry.LatencyMs,
        CreatedAt = entry.CreatedAt,
    });
}
