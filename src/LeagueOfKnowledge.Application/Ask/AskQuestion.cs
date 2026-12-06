using System.Diagnostics;
using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using MediatR;

namespace LeagueOfKnowledge.Application.Ask;

/// <summary>RF-14: pregunta en lenguaje natural sobre la cuenta analizada.</summary>
public sealed record AskQuestionCommand(Guid AccountId, string Question) : IRequest<AskQuestionResult>;

/// <param name="ToolsUsed">Herramientas ejecutadas, en el orden en que se llamaron por primera vez.</param>
/// <param name="BasedOn">Texto para el cliente ("basado en: …"); null si el modelo no usó ninguna herramienta.</param>
public sealed record AskQuestionResult(string Answer, IReadOnlyList<string> ToolsUsed, string? BasedOn);

public sealed class AskQuestionValidator : AbstractValidator<AskQuestionCommand>
{
    /// <summary>OWASP API4 (RF-14 CA1).</summary>
    public const int MaxLength = 500;

    public AskQuestionValidator()
    {
        RuleFor(c => c.Question)
            .Must(q => !string.IsNullOrWhiteSpace(q)).WithMessage("La pregunta no puede estar vacía.")
            .MaximumLength(MaxLength).WithMessage($"La pregunta puede tener hasta {MaxLength} caracteres.");
    }
}

public sealed class AskQuestionHandler(
    IAccountRepository accounts,
    IAskAssistant assistant,
    IAskLogRepository logs,
    IUnitOfWork unitOfWork,
    IClock clock) : IRequestHandler<AskQuestionCommand, AskQuestionResult>
{
    public async Task<AskQuestionResult> Handle(AskQuestionCommand request, CancellationToken cancellationToken)
    {
        _ = await accounts.GetAsync(request.AccountId, cancellationToken)
            ?? throw new NotFoundException("la cuenta", request.AccountId);

        var question = request.Question.Trim();
        var started = Stopwatch.GetTimestamp();
        var answer = await assistant.AskAsync(request.AccountId, question, cancellationToken);
        var latency = Stopwatch.GetElapsedTime(started);

        // Solo herramientas conocidas: el modelo puede nombrar alguna que no existe (spike S-05).
        var tools = answer.ToolsUsed.Where(AskTools.Labels.ContainsKey).Distinct().ToList();

        logs.Add(new AskLogEntry(Guid.NewGuid(), request.AccountId, question, tools, (int)latency.TotalMilliseconds, clock.UtcNow));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AskQuestionResult(
            answer.Text,
            tools,
            tools.Count == 0 ? null : $"basado en: {string.Join(", ", tools.Select(t => AskTools.Labels[t]))}");
    }
}
