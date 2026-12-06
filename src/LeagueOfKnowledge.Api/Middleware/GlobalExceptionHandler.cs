using FluentValidation;
using LeagueOfKnowledge.Api.Localization;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Common;
using LeagueOfKnowledge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace LeagueOfKnowledge.Api.Middleware;

/// <summary>
/// Traduce las excepciones no controladas a <c>application/problem+json</c> (RFC 9457).
/// El título lo localiza <see cref="Configuration.ProblemDetailsSetup"/> según el código de estado.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IStringLocalizer<SharedResource> localizer,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException validation => CreateValidationProblem(validation),
            NotFoundException => CreateProblem(StatusCodes.Status404NotFound, localizer["NotFoundDetail"]),
            ConflictException conflict => CreateConflictProblem(conflict),
            _ when DatabaseSetup.IsActiveSyncJobConflict(exception) => CreateProblem(StatusCodes.Status409Conflict, localizer["Sync.EnCurso"]),
            RiotGatewayException riot => CreateRiotProblem(riot),
            AssistantUnavailableException => CreateProblem(StatusCodes.Status503ServiceUnavailable, localizer["AskUnavailableDetail"]),
            DomainException domain => CreateDomainProblem(domain),
            _ => CreateUnexpectedProblem(exception),
        };

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private ProblemDetails CreateValidationProblem(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).ToArray());

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Detail = localizer["ValidationFailedDetail"],
        };
        problem.Extensions["errors"] = errors;
        return problem;
    }

    private static ProblemDetails CreateProblem(int status, string detail) => new() { Status = status, Detail = detail };

    private ProblemDetails CreateConflictProblem(ConflictException exception)
    {
        var detail = localizer[exception.Code];
        var problem = CreateProblem(StatusCodes.Status409Conflict, detail.ResourceNotFound ? exception.Message : detail.Value);
        if (exception is SyncAlreadyRunningException running)
        {
            problem.Extensions["activeSyncJobId"] = running.ActiveSyncJobId;
        }

        return problem;
    }

    // El mensaje de la excepción puede traer rutas de Riot: al cliente le llega solo el texto localizado.
    private ProblemDetails CreateRiotProblem(RiotGatewayException exception)
    {
        logger.LogWarning(exception, "Falla al consultar Riot: {Failure}", exception.Failure);
        return CreateProblem(StatusCodes.Status502BadGateway, localizer[$"Riot.{exception.Failure}"]);
    }

    private ProblemDetails CreateDomainProblem(DomainException exception)
    {
        var detail = localizer[exception.Code];
        return new ProblemDetails
        {
            Status = StatusCodes.Status422UnprocessableEntity,
            Detail = detail.ResourceNotFound ? exception.Message : detail.Value,
        };
    }

    private ProblemDetails CreateUnexpectedProblem(Exception exception)
    {
        logger.LogError(exception, "Excepción no controlada");

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Detail = localizer["UnexpectedErrorDetail"],
        };

        // OWASP API8: el detalle técnico solo se expone en Development.
        if (environment.IsDevelopment())
        {
            problem.Extensions["exception"] = exception.ToString();
        }

        return problem;
    }
}
