using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Abstractions;

public interface IAccountOperations
{
    /// <summary>The accounts the signed-in account can start a chat with.</summary>
    Task<List<AccountDto>> GetAccountsAsync(string accountId, CancellationToken cancellationToken);
}
