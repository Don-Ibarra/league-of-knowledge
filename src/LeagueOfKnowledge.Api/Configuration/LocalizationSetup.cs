namespace LeagueOfKnowledge.Api.Configuration;

public static class LocalizationSetup
{
    public const string DefaultCulture = "es-AR";
    private static readonly string[] SupportedCultures = [DefaultCulture, "en"];

    /// <summary>La cultura sale de <c>Accept-Language</c>; si no se manda o no está soportada, es-AR.</summary>
    public static IServiceCollection AddApiLocalization(this IServiceCollection services)
    {
        services.AddLocalization();
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(DefaultCulture)
                .AddSupportedCultures(SupportedCultures)
                .AddSupportedUICultures(SupportedCultures);
            options.ApplyCurrentCultureToResponseHeaders = true;
        });

        return services;
    }
}
