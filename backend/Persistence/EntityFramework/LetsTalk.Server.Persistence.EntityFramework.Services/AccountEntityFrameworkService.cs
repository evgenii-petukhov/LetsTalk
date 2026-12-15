using AutoMapper;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;
using LetsTalk.Server.Persistence.Enums;
using Microsoft.EntityFrameworkCore;

namespace LetsTalk.Server.Persistence.EntityFramework.Services;

public class AccountEntityFrameworkService(
    IAccountRepository accountRepository,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    IEntityFactory entityFactory,
    IEntityIdCodec codec) : IAccountAgnosticService
{
    private readonly IAccountRepository _accountRepository = accountRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IMapper _mapper = mapper;
    private readonly IEntityFactory _entityFactory = entityFactory;
    private readonly IEntityIdCodec _codec = codec;

    public async Task<string> GetOrCreateAsync(AccountTypes accountType, string email, CancellationToken cancellationToken = default)
    {
        var account = await _accountRepository.GetByEmailAsync(email, accountType, cancellationToken);

        if (account != null)
        {
            return _codec.Encode(EntityKind.Account, account.Id);
        }

        try
        {
            account = _entityFactory.CreateAccount((int)accountType, email!);
            await _accountRepository.CreateAsync(account, cancellationToken);
            await _unitOfWork.SaveAsync(cancellationToken);

            return _codec.Encode(EntityKind.Account, account.Id);
        }
        catch (DbUpdateException)
        {
            var existing = await _accountRepository.GetByEmailAsync(email, accountType, cancellationToken);

            return _codec.Encode(EntityKind.Account, existing.Id);
        }
    }

    public async Task<List<AccountServiceModel>> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await _accountRepository.GetAccountsAsync(cancellationToken);

        return _mapper.Map<List<AccountServiceModel>>(accounts);
    }

    public Task<bool> IsAccountIdValidAsync(string id, CancellationToken cancellationToken = default)
    {
        return _codec.TryDecode(EntityKind.Account, id, out var accountId)
            ? _accountRepository.IsAccountIdValidAsync(accountId, cancellationToken)
            : Task.FromResult(false);
    }
}
