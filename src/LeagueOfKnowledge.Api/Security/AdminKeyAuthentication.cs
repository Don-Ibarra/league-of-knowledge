using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using LeagueOfKnowledge.Api.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace LeagueOfKnowledge.Api.Security;

public sealed class AdminOptions
{
    public const string SectionName = "Admin";

    /// <summary><c>ADMIN__APIKEY</c>. Sin valor, ninguna clave es válida y los comandos devuelven <c>403</c>.</summary>
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// OWASP API2/API5 (§8.1): los comandos de escritura exigen <c>X-Admin-Key</c>. Sin header no hay identidad
/// (<c>401</c>); con header se autentica, pero el claim de administrador solo aparece si la clave coincide (<c>403</c>).
/// </summary>
public sealed class AdminKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IOptionsMonitor<AdminOptions> adminOptions,
    IProblemDetailsService problemDetails,
    IStringLocalizer<SharedResource> localizer)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, loggerFactory, encoder)
{
    public const string SchemeName = "AdminKey";
    public const string HeaderName = "X-Admin-Key";
    public const string AdminClaim = "admin";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var provided) || string.IsNullOrEmpty(provided.ToString()))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var claims = IsValid(provided.ToString(), adminOptions.CurrentValue.ApiKey)
            ? new[] { new Claim(AdminClaim, "true") }
            : [];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        WriteProblemAsync(StatusCodes.Status401Unauthorized, "AdminKeyMissingDetail");

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        WriteProblemAsync(StatusCodes.Status403Forbidden, "AdminKeyInvalidDetail");

    // Se comparan los hashes para que el tiempo no dependa del largo ni de cuántos caracteres coinciden.
    private static bool IsValid(string provided, string expected) =>
        !string.IsNullOrEmpty(expected)
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));

    private async Task WriteProblemAsync(int status, string detailKey)
    {
        Response.StatusCode = status;
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = Context,
            ProblemDetails = new ProblemDetails { Status = status, Detail = localizer[detailKey] },
        });
    }
}

public static class AdminSecuritySetup
{
    public const string AdminPolicy = "Admin";

    public static IServiceCollection AddAdminSecurity(this IServiceCollection services)
    {
        services.AddOptions<AdminOptions>().BindConfiguration(AdminOptions.SectionName);
        services.AddAuthentication(AdminKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, AdminKeyAuthenticationHandler>(AdminKeyAuthenticationHandler.SchemeName, null);
        services.AddAuthorizationBuilder()
            .AddPolicy(AdminPolicy, policy => policy
                .AddAuthenticationSchemes(AdminKeyAuthenticationHandler.SchemeName)
                .RequireClaim(AdminKeyAuthenticationHandler.AdminClaim));

        return services;
    }
}
