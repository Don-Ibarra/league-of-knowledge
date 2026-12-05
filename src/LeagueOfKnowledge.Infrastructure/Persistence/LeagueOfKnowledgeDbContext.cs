using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence;

public sealed class LeagueOfKnowledgeDbContext(DbContextOptions<LeagueOfKnowledgeDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LeagueOfKnowledgeDbContext).Assembly);
    }
}
