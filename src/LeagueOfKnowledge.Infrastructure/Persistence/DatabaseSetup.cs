using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LeagueOfKnowledge.Infrastructure.Persistence;

/// <summary>Operaciones de base que necesita el arranque de la Api, sin exponerle el <see cref="DbContext"/>.</summary>
public static class DatabaseSetup
{
    public const string ActiveSyncJobIndex = "ux_sync_jobs_account_id_active";

    private const string UniqueViolation = "23505";

    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LeagueOfKnowledgeDbContext>().Database.MigrateAsync(cancellationToken);
    }

    public static async Task<bool> HasChampionsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LeagueOfKnowledgeDbContext>().Champions.AnyAsync(cancellationToken);
    }

    /// <summary>
    /// Dos <c>POST /sync</c> simultáneos pasan el chequeo de Application y el segundo choca con el índice único
    /// parcial de jobs activos (RF-02 CA6). La Api lo informa como <c>409</c>, igual que el caso secuencial.
    /// </summary>
    public static bool IsActiveSyncJobConflict(Exception exception) =>
        exception is DbUpdateException { InnerException: PostgresException { SqlState: UniqueViolation, ConstraintName: ActiveSyncJobIndex } };
}
