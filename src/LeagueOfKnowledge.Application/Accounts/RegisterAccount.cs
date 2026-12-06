using FluentValidation;
using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using LeagueOfKnowledge.Domain.Accounts;
using LeagueOfKnowledge.Domain.Common;
using MediatR;

namespace LeagueOfKnowledge.Application.Accounts;

/// <summary>RF-01: registra la cuenta a analizar a partir de su Riot ID (<c>nombre#tag</c>).</summary>
public sealed record RegisterAccountCommand(string RiotId, Platform Platform) : IRequest<RegisterAccountResult>;

/// <summary><see cref="Created"/> distingue <c>201</c> de <c>200</c> (RF-01 CA2).</summary>
public sealed record RegisterAccountResult(AccountDto Account, bool Created);

public sealed class RegisterAccountValidator : AbstractValidator<RegisterAccountCommand>
{
    public RegisterAccountValidator()
    {
        RuleFor(c => c.RiotId)
            .NotEmpty()
            .Must(BeAValidRiotId)
            .WithMessage("El Riot ID debe tener el formato nombre#tag: nombre de 3 a 16 caracteres y tag de 3 a 5, sin espacios en el tag.");

        // OWASP API7: la plataforma define el host de Riot, así que solo se aceptan valores del enum cerrado.
        RuleFor(c => c.Platform).IsInEnum();
    }

    private static bool BeAValidRiotId(string value)
    {
        try
        {
            _ = Domain.Accounts.RiotId.Parse(value);
            return true;
        }
        catch (DomainValidationException)
        {
            return false;
        }
    }
}

public sealed class RegisterAccountHandler(
    IRiotGateway riot,
    IAccountRepository accounts,
    IUnitOfWork unitOfWork,
    IClock clock) : IRequestHandler<RegisterAccountCommand, RegisterAccountResult>
{
    public async Task<RegisterAccountResult> Handle(RegisterAccountCommand request, CancellationToken cancellationToken)
    {
        var riotId = RiotId.Parse(request.RiotId);
        var riotAccount = await riot.FindAccountAsync(riotId, cancellationToken)
            ?? throw new NotFoundException("la cuenta de Riot", riotId);

        // La identidad es el PUUID: el Riot ID puede cambiar y la cuenta sigue siendo la misma.
        if (await accounts.FindByPuuidAsync(riotAccount.Puuid, cancellationToken) is { } existing)
        {
            return new RegisterAccountResult(existing.ToDto(), Created: false);
        }

        var account = TrackedAccount.Register(riotAccount.Puuid, riotAccount.RiotId, request.Platform, clock.UtcNow);
        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new RegisterAccountResult(account.ToDto(), Created: true);
    }
}
