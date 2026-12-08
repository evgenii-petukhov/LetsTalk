using HotChocolate.Types;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.GraphQL.Types;

public sealed class AccountType : ObjectType<AccountDto>
{
    protected override void Configure(IObjectTypeDescriptor<AccountDto> descriptor) => descriptor.Name("Account");
}
