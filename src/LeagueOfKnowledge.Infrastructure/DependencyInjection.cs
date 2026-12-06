using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Infrastructure.Ai;
using LeagueOfKnowledge.Infrastructure.Caching;
using LeagueOfKnowledge.Infrastructure.DataDragon;
using LeagueOfKnowledge.Infrastructure.Persistence;
using LeagueOfKnowledge.Infrastructure.Persistence.Repositories;
using LeagueOfKnowledge.Infrastructure.Riot;
using LeagueOfKnowledge.Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace LeagueOfKnowledge.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Se configura con la variable de entorno <c>CONNECTIONSTRINGS__LEAGUEOFKNOWLEDGE</c>.</summary>
    public const string ConnectionStringName = "LeagueOfKnowledge";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        AddPersistence(services);
        AddRiot(services);
        AddDataDragon(services);
        AddAi(services);

        services.AddSingleton<SyncQueue>();
        services.AddSingleton<ISyncQueue>(provider => provider.GetRequiredService<SyncQueue>());
        services.AddHostedService<SyncWorker>();

        services.AddMemoryCache();
        services.AddSingleton<IReportCache, MemoryReportCache>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        return services;
    }

    private static void AddPersistence(IServiceCollection services)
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
        services.AddScoped<IAskLogRepository, AskLogRepository>();
    }

    private static void AddRiot(IServiceCollection services)
    {
        services.AddOptions<RiotOptions>()
            .BindConfiguration(RiotOptions.SectionName)
            .Validate(o => RiotOptions.RegionalRoutes.Contains(o.RegionalRoute), "Riot:RegionalRoute no es una ruta regional válida.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.UserAgent), "Riot:UserAgent es obligatorio (Cloudflare rechaza el de defecto).")
            .Validate(
                o => o is { ShortWindowLimit: > 0, LongWindowLimit: > 0, MaxRateLimitedRetries: >= 0, MaxTransientRetries: >= 0 and <= 3 },
                "Los límites de Riot deben ser positivos y los reintentos ante 5xx, como máximo 3.")
            .ValidateOnStart();

        services.AddSingleton<RiotRateLimiter>();
        services.AddTransient<RiotRateLimitingHandler>();
        services.AddSingleton<IMatchPayloadParser, MatchPayloadParser>();

        // De afuera hacia adentro: reintentos exponenciales ante 5xx → rate limit y 429 → timeout por intento.
        // El timeout va adentro del limitador para no cortar un pedido que solo está esperando turno.
        var riot = services.AddHttpClient<IRiotGateway, RiotGateway>((provider, client) =>
            {
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(provider.GetRequiredService<IOptions<RiotOptions>>().Value.UserAgent);
            });
        riot.AddResilienceHandler("riot-reintentos", (pipeline, context) =>
            {
                var options = context.ServiceProvider.GetRequiredService<IOptions<RiotOptions>>().Value;
                pipeline.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = Math.Max(options.MaxTransientRetries, 1),
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true,
                    Delay = options.TransientRetryBaseDelay,
                    ShouldRetryAfterHeader = false,
                    ShouldHandle = args => ValueTask.FromResult(
                        options.MaxTransientRetries > 0 && args.Outcome switch
                        {
                            { Exception: HttpRequestException or Polly.Timeout.TimeoutRejectedException } => true,
                            { Result: { } response } => (int)response.StatusCode >= 500,
                            _ => false,
                        }),
                });
            });
        riot.AddHttpMessageHandler<RiotRateLimitingHandler>();
        riot.AddResilienceHandler("riot-timeout", (pipeline, context) =>
                pipeline.AddTimeout(context.ServiceProvider.GetRequiredService<IOptions<RiotOptions>>().Value.AttemptTimeout));
    }

    private static void AddAi(IServiceCollection services)
    {
        services.AddOptions<AiOptions>().BindConfiguration(AiOptions.SectionName);
        services.AddSingleton<ChatClientProvider>();
        services.AddScoped<IAskAssistant, AskAssistant>();
    }

    private static void AddDataDragon(IServiceCollection services)
    {
        services.AddOptions<DataDragonOptions>().BindConfiguration(DataDragonOptions.SectionName);
        services.AddHttpClient<IDataDragonClient, DataDragonClient>((provider, client) =>
                client.DefaultRequestHeaders.UserAgent.ParseAdd(provider.GetRequiredService<IOptions<RiotOptions>>().Value.UserAgent))
            .AddStandardResilienceHandler();
    }
}
