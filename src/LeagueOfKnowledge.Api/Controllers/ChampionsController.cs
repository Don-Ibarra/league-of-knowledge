using Asp.Versioning;
using LeagueOfKnowledge.Api.Security;
using LeagueOfKnowledge.Application.Champions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeagueOfKnowledge.Api.Controllers;

/// <summary>Catálogo de campeones de Data Dragon (RF-15).</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/champions")]
public sealed class ChampionsController(ISender sender) : ControllerBase
{
    /// <summary>Descarga la versión vigente de Data Dragon y actualiza el catálogo y las clases.</summary>
    [HttpPost("sync")]
    [Authorize(Policy = AdminSecuritySetup.AdminPolicy)]
    [ProducesResponseType<SyncChampionsResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public Task<SyncChampionsResult> Sync(CancellationToken cancellationToken) =>
        sender.Send(new SyncChampionsCommand(), cancellationToken);
}
