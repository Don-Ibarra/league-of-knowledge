using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LeagueOfKnowledge.Infrastructure.Persistence;

/// <summary>
/// Solo para <c>dotnet ef migrations</c>: generar una migración no se conecta a la base, así que alcanza
/// con una cadena de ejemplo sin credenciales reales. En ejecución se usa la de <c>AddInfrastructure</c>.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LeagueOfKnowledgeDbContext>
{
    public LeagueOfKnowledgeDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<LeagueOfKnowledgeDbContext>()
            .UseNpgsql("Host=localhost;Database=league_of_knowledge")
            .Options);
}
