using Asp.Versioning;
using LeagueOfKnowledge.Api.Contracts;
using LeagueOfKnowledge.Api.Security;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LeagueOfKnowledge.Api.Controllers;

/// <summary>Cuentas analizadas (RF-01).</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/accounts")]
public sealed class AccountsController(ISender sender) : ControllerBase
{
    /// <summary>Registra una cuenta por Riot ID. Idempotente: si ya existe, la devuelve con <c>200</c>.</summary>
    [HttpPost]
    [Authorize(Policy = AdminSecuritySetup.AdminPolicy)]
    [ProducesResponseType<AccountDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<AccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    public async Task<ActionResult<AccountDto>> Register(RegisterAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RegisterAccountCommand(request.RiotId, request.Platform!.Value.ToDomain()), cancellationToken);
        return result.Created
            ? CreatedAtAction(nameof(Get), new { accountId = result.Account.Id, version = "1" }, result.Account)
            : Ok(result.Account);
    }

    [HttpGet("{accountId:guid}")]
    [ProducesResponseType<AccountDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<AccountDto> Get(Guid accountId, CancellationToken cancellationToken) =>
        sender.Send(new GetAccountQuery(accountId), cancellationToken);
}
