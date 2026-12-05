using FluentValidation;
using MediatR;

namespace LeagueOfKnowledge.Application.Behaviors;

/// <summary>
/// Ejecuta todos los validadores del request antes del handler.
/// Si alguno falla, lanza <see cref="ValidationException"/> y el handler no se ejecuta.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var validatorList = validators.ToList();
        if (validatorList.Count == 0)
        {
            return await next();
        }

        // Un contexto por validador: el contexto acumula fallas, y compartirlo duplicaría errores.
        var results = await Task.WhenAll(validatorList.Select(validator =>
            validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken)));

        var failures = results.SelectMany(result => result.Errors).ToList();
        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return await next();
    }
}
