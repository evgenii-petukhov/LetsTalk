using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.API.Operations.Abstractions;
using LetsTalk.Server.Models.Dtos;
using MediatR;

namespace LetsTalk.Server.API.Operations;

public sealed class AccountOperations(IMediator mediator) : IAccountOperations
{
    public Task<List<AccountDto>> GetAccountsAsync(string accountId, CancellationToken cancellationToken) =>
        mediator.Send(new GetAccountsQuery(accountId), cancellationToken);
}
