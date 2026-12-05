using LeagueOfKnowledge.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LeagueOfKnowledge.Api.HealthChecks;

public sealed class DatabaseHealthCheck(LeagueOfKnowledgeDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("No se pudo conectar a la base de datos.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Sin cadena de conexión configurada, EF Core lanza en vez de devolver false.
            return HealthCheckResult.Unhealthy("La base de datos no está configurada o no responde.", exception);
        }
    }
}
