using System.Globalization;
using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Domain.Matches;

namespace LeagueOfKnowledge.Application.Common;

/// <summary>Valores de <c>queue=solo|flex|all</c> (§9.1).</summary>
public enum QueueFilter
{
    All,
    Solo,
    Flex,
}

/// <summary>Filtros comunes de las consultas de análisis (RF-06 CA2). <see cref="To"/> es excluyente.</summary>
public sealed record AnalysisFilter(QueueFilter Queue = QueueFilter.All, DateTimeOffset? From = null, DateTimeOffset? To = null)
{
    public static AnalysisFilter All { get; } = new();

    public MatchFilter ToMatchFilter() => new(
        Queue switch
        {
            QueueFilter.Solo => Domain.Matches.Queue.Solo,
            QueueFilter.Flex => Domain.Matches.Queue.Flex,
            _ => null,
        },
        From,
        To);

    /// <summary>Parte de la clave del cache: dos filtros iguales comparten reporte.</summary>
    public string CacheKey => string.Create(CultureInfo.InvariantCulture, $"{Queue}|{From:O}|{To:O}");
}

public sealed class AnalysisFilterValidator : AbstractValidator<AnalysisFilter>
{
    public AnalysisFilterValidator()
    {
        RuleFor(f => f.Queue).IsInEnum();
        RuleFor(f => f.To)
            .GreaterThan(f => f.From)
            .When(f => f.From is not null && f.To is not null)
            .WithMessage("La fecha 'to' tiene que ser posterior a 'from'.");
    }
}
