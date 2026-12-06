using System.Text.RegularExpressions;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Sync;
using LeagueOfKnowledge.Infrastructure.Persistence.Records;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfKnowledge.Infrastructure.Persistence;

public sealed partial class LeagueOfKnowledgeDbContext(DbContextOptions<LeagueOfKnowledgeDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<TrackedAccount> Accounts => Set<TrackedAccount>();

    public DbSet<SyncJob> SyncJobs => Set<SyncJob>();

    public DbSet<MatchRecord> Matches => Set<MatchRecord>();

    public DbSet<ParticipantRecord> Participants => Set<ParticipantRecord>();

    public DbSet<RawMatchPayload> RawMatchPayloads => Set<RawMatchPayload>();

    public DbSet<ChampionRecord> Champions => Set<ChampionRecord>();

    public DbSet<ChampionClassOverrideRecord> ChampionClassOverrides => Set<ChampionClassOverrideRecord>();

    public DbSet<AskLogRecord> AskLogs => Set<AskLogRecord>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LeagueOfKnowledgeDbContext).Assembly);
        UseSnakeCaseNames(modelBuilder);
    }

    /// <summary>
    /// Columnas, claves e índices en snake_case, el estilo habitual de PostgreSQL, sin agregar paquetes.
    /// Los nombres puestos a mano en las configuraciones ya están en snake_case y no cambian.
    /// </summary>
    private static void UseSnakeCaseNames(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));
            }

            foreach (var key in entity.GetKeys())
            {
                key.SetName(ToSnakeCase(key.GetName()!));
            }

            foreach (var foreignKey in entity.GetForeignKeys())
            {
                foreignKey.SetConstraintName(ToSnakeCase(foreignKey.GetConstraintName()!));
            }

            foreach (var index in entity.GetIndexes())
            {
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName()!));
            }
        }
    }

    internal static string ToSnakeCase(string name) => WordBoundary().Replace(name, "_").ToLowerInvariant();

    // Corta antes de una mayúscula o un número que siguen a una minúscula ("GoldAt15" → gold_at_15)
    // y antes de una mayúscula que sigue a un número ("At15Diff" → at_15_diff).
    [GeneratedRegex("(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
