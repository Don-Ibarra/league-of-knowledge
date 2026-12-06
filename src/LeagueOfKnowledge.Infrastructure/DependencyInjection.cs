using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Infrastructure.Caching;
using LeagueOfKnowledge.Infrastructure.Persistence;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeagueOfKnowledge.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Se configura con la variable de entorno <c>CONNECTIONSTRINGS__LEAGUEOFKNOWLEDGE</c>.</summary>
    public const string ConnectionStringName = "LeagueOfKnowledge";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // La cadena se lee al crear el contexto y no al registrar, para que los tests
        // de integración puedan inyectar la de su contenedor de PostgreSQL.
        services.AddDbContext<LeagueOfKnowledgeDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)));

        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<LeagueOfKnowledgeDbContext>());
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<ISyncJobRepository, SyncJobRepository>();
        services.AddScoped<IChampionRepository, ChampionRepository>();

        services.AddMemoryCache();
        services.AddSingleton<IReportCache, MemoryReportCache>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }
}
