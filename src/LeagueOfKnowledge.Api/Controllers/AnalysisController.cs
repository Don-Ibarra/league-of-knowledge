using Asp.Versioning;
using LeagueOfKnowledge.Api.Contracts;
using LeagueOfKnowledge.Application.Accounts;
using LeagueOfKnowledge.Application.Analysis;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace LeagueOfKnowledge.Api.Controllers;

/// <summary>Análisis por contexto de una cuenta (RF-06, RF-07, RF-08, RF-12, RF-13).</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/accounts/{accountId:guid}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
public sealed class AnalysisController(ISender sender) : ControllerBase
{
    /// <summary>Totales, winrate con intervalo de Wilson, rango actual, roles y los 3 insights principales.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<AccountSummaryDto>(StatusCodes.Status200OK)]
    public Task<AccountSummaryDto> GetSummary(Guid accountId, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetAccountSummaryQuery(accountId, query.ToFilter()), cancellationToken);

    /// <summary>Estadísticas por rol, con rol principal y secundario.</summary>
    [HttpGet("roles")]
    [ProducesResponseType<RolesOverviewDto>(StatusCodes.Status200OK)]
    public Task<RolesOverviewDto> GetRoles(Guid accountId, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetRolesOverviewQuery(accountId, query.ToFilter()), cancellationToken);

    /// <summary>Reporte de un rol: clases de campeón, comparación contra el rival de línea, factores de victoria e insights.</summary>
    [HttpGet("roles/{role}/report")]
    [ProducesResponseType<RoleReportDto>(StatusCodes.Status200OK)]
    public Task<RoleReportDto> GetRoleReport(
        Guid accountId, RoleCode role, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetRoleReportQuery(accountId, role.ToDomain(), query.ToFilter()), cancellationToken);

    /// <summary>
    /// Pool de campeones del rol: partidas, winrate con intervalo de Wilson, victorias netas, oro al 15 contra el rival,
    /// clasificación (Fuerte, Debil, Neutral o SinEvidencia con menos de 10 partidas) y tendencia desde 20 partidas.
    /// </summary>
    [HttpGet("roles/{role}/champions")]
    [ProducesResponseType<ChampionPoolDto>(StatusCodes.Status200OK)]
    public Task<ChampionPoolDto> GetChampionPool(
        Guid accountId, RoleCode role, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetChampionPoolQuery(accountId, role.ToDomain(), query.ToFilter()), cancellationToken);

    /// <summary>
    /// Rendimiento del rol según la clase del rival de línea y campeones propios seguros para elegir temprano
    /// o que dependen del matchup.
    /// </summary>
    [HttpGet("roles/{role}/matchups")]
    [ProducesResponseType<MatchupsDto>(StatusCodes.Status200OK)]
    public Task<MatchupsDto> GetMatchups(
        Guid accountId, RoleCode role, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetMatchupsQuery(accountId, role.ToDomain(), query.ToFilter()), cancellationToken);

    /// <summary>
    /// Hasta 3 puntos de quiebre de la curva de victorias netas y qué cambió alrededor de cada uno (roles, clases,
    /// campeones y métricas). Hacen falta al menos 60 partidas válidas.
    /// </summary>
    [HttpGet("break-points")]
    [ProducesResponseType<BreakPointsDto>(StatusCodes.Status200OK)]
    public Task<BreakPointsDto> GetBreakPoints(Guid accountId, [FromQuery] AnalysisQuery query, CancellationToken cancellationToken) =>
        sender.Send(new GetBreakPointsQuery(accountId, query.ToFilter()), cancellationToken);

    /// <summary>Curva de victorias netas por partida (<c>granularity=match</c>), por semana (<c>week</c>) o las dos.</summary>
    [HttpGet("net-wins")]
    [ProducesResponseType<NetWinsCurveDto>(StatusCodes.Status200OK)]
    public Task<NetWinsCurveDto> GetNetWins(
        Guid accountId,
        [FromQuery] AnalysisQuery query,
        [FromQuery] RoleCode? role,
        [FromQuery] NetWinsGranularity? granularity,
        CancellationToken cancellationToken) =>
        sender.Send(new GetNetWinsCurveQuery(accountId, query.ToFilter(), role?.ToDomain(), granularity), cancellationToken);
}
