using Asp.Versioning;

namespace LeagueOfKnowledge.Api.Configuration;

public static class VersioningAndOpenApiSetup
{
    public const string CurrentDocument = "v1";

    /// <summary>
    /// Versionado por URL (<c>/api/v{version}</c>, ADR-002) y un documento OpenAPI 3.1 por versión
    /// (<c>/openapi/v1.json</c>). Los controllers usan <c>[ApiVersion(1)]</c> y
    /// <c>[Route("api/v{version:apiVersion}/...")]</c>.
    /// </summary>
    public static IServiceCollection AddApiVersioningAndOpenApi(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1);
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'V";
                options.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi(options => options.Document.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "League of Knowledge API";
                document.Info.Description =
                    "Análisis por contexto de una cuenta de League of Legends: segmentación por rol y clase, " +
                    "comparación contra el rival de línea y devoluciones en lenguaje claro.";
                return Task.CompletedTask;
            }));

        return services;
    }

    public static WebApplication MapApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi().WithDocumentPerVersion();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint($"/openapi/{CurrentDocument}.json", $"League of Knowledge API {CurrentDocument}");
            options.RoutePrefix = "swagger";
        });

        return app;
    }
}
