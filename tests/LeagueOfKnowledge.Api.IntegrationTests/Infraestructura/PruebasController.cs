using Asp.Versioning;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace LeagueOfKnowledge.Api.IntegrationTests.Infraestructura;

[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/pruebas")]
public sealed class PruebasController : ControllerBase
{
    [HttpGet("ok")]
    public IActionResult Ok200() => Ok(new { estado = "ok" });

    [HttpGet("validacion")]
    public IActionResult FallaDeValidacion() =>
        throw new ValidationException([new ValidationFailure("GameName", "El nombre es obligatorio.")]);

    [HttpGet("error")]
    public IActionResult ErrorInesperado() =>
        throw new InvalidOperationException("Detalle interno que no debe llegar al cliente.");
}
