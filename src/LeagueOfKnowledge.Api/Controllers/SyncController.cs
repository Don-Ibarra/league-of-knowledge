using Asp.Versioning;
using LeagueOfKnowledge.Api.Contracts;
using LeagueOfKnowledge.Api.Security;
using LeagueOfKnowledge.Application.Sync;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeagueOfKnowledge.Api.Controllers;

/// <summary>Sincronización del historial en segundo plano (RF-02, RF-03, RF-05).</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/accounts/{accountId:guid}/sync")]
public sealed class SyncController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Encola una sincronización y responde enseguida con <c>202</c> y <c>Location</c> al estado del job.
    /// <c>mode=incremental</c> descarga solo lo posterior a la última partida guardada.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = AdminSecuritySetup.AdminPolicy)]
    [ProducesResponseType<StartSyncResult>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<StartSyncResult>> Start(
        Guid accountId, [FromQuery] SyncModeCode mode = SyncModeCode.Initial, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new StartSyncCommand(accountId, mode.ToDomain()), cancellationToken);
        return AcceptedAtAction(nameof(GetStatus), new { accountId, jobId = result.SyncJobId, version = "1" }, result);
    }

    [HttpGet("{jobId:guid}")]
    [ProducesResponseType<SyncStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<SyncStatusDto> GetStatus(Guid accountId, Guid jobId, CancellationToken cancellationToken) =>
        sender.Send(new GetSyncStatusQuery(accountId, jobId), cancellationToken);
}
