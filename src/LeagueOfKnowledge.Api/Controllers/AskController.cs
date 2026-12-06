using Asp.Versioning;
using LeagueOfKnowledge.Api.Configuration;
using LeagueOfKnowledge.Api.Contracts;
using LeagueOfKnowledge.Application.Ask;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LeagueOfKnowledge.Api.Controllers;

/// <summary>Preguntas en lenguaje natural sobre la cuenta (RF-14).</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/accounts/{accountId:guid}/ask")]
public sealed class AskController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Responde una pregunta con datos de la cuenta. Las cifras salen de herramientas de solo lectura;
    /// <c>basedOn</c> lista las que se usaron. Máximo 10 preguntas por minuto por cliente.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitingSetup.AskPolicy)]
    [ProducesResponseType<AskQuestionResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<AskQuestionResult> Ask(Guid accountId, AskRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AskQuestionCommand(accountId, request.Question), cancellationToken);
}
