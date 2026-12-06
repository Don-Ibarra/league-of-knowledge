using LeagueOfKnowledge.Api.Configuration;
using LeagueOfKnowledge.Api.HealthChecks;
using LeagueOfKnowledge.Api.Middleware;
using LeagueOfKnowledge.Api.Security;
using LeagueOfKnowledge.Application;
using LeagueOfKnowledge.Infrastructure;
using Serilog;
using Serilog.Formatting.Compact;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();

builder.Services.AddApiLocalization();
builder.Services.AddApiProblemDetails();
builder.Services.AddApiVersioningAndOpenApi();
builder.Services.AddApiRateLimiting();
builder.Services.AddApiHealthChecks();
builder.Services.AddAdminSecurity();
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

var app = builder.Build();

// El orden importa: la cultura y el correlation ID se fijan antes que el manejo de errores,
// para que los ProblemDetails y los logs de cualquier error ya los tengan.
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseRequestLocalization();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapApiDocumentation();
app.MapApiHealthChecks();
app.MapControllers();

await app.PrepareDatabaseAsync();
await app.RunAsync();

public partial class Program;
