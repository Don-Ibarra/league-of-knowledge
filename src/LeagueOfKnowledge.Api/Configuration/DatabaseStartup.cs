using LeagueOfKnowledge.Application.Champions;
using LeagueOfKnowledge.Infrastructure.Persistence;
using MediatR;

namespace LeagueOfKnowledge.Api.Configuration;

public static partial class DatabaseStartup
{
    /// <summary>Activa la migración al iniciar fuera de Development; el compose la prende (§10.5).</summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>
    /// En Development, o con <see cref="MigrateOnStartupKey"/> en <c>true</c> (§10.3, §10.5): aplica las migraciones
    /// pendientes y, si el catálogo está vacío, lo baja de Data Dragon (RF-15 CA1). Sin red la API levanta igual;
    /// el catálogo se puede cargar después con <c>POST /api/v1/champions/sync</c>.
    /// </summary>
    public static async Task PrepareDatabaseAsync(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment() && !app.Configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            return;
        }

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseStartup));
        await DatabaseSetup.MigrateAsync(app.Services, app.Lifetime.ApplicationStopping);
        if (await DatabaseSetup.HasChampionsAsync(app.Services, app.Lifetime.ApplicationStopping))
        {
            return;
        }

        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new SyncChampionsCommand(), app.Lifetime.ApplicationStopping);
            LogChampionsSynced(logger, result.Saved, result.Version);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogChampionsSyncFailed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Catálogo de campeones cargado: {Saved} campeones de Data Dragon {Version}")]
    private static partial void LogChampionsSynced(ILogger logger, int saved, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo cargar el catálogo de Data Dragon; la API sigue sin él")]
    private static partial void LogChampionsSyncFailed(ILogger logger, Exception exception);
}
