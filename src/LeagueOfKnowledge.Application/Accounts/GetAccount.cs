using LeagueOfKnowledge.Application.Abstractions;
using LeagueOfKnowledge.Application.Common;
using MediatR;

namespace LeagueOfKnowledge.Application.Accounts;

public sealed record GetAccountQuery(Guid AccountId) : IRequest<AccountDto>;

public sealed class GetAccountHandler(IAccountRepository accounts) : IRequestHandler<GetAccountQuery, AccountDto>
{
    public async Task<AccountDto> Handle(GetAccountQuery request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(request.AccountId, cancellationToken)
            ?? throw new NotFoundException("la cuenta", request.AccountId);

        return account.ToDto();
    }
}
