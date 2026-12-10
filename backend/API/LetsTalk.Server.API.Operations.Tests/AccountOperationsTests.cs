using FluentAssertions;
using LetsTalk.Server.API.Core.Features.Account.Queries.GetAccounts;
using LetsTalk.Server.Models.Dtos;

namespace LetsTalk.Server.API.Operations.Tests;

[TestFixture]
public class AccountOperationsTests
{
    private OperationsFixture _fixture = null!;
    private AccountOperations _operations = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new OperationsFixture();
        _operations = new AccountOperations(_fixture.Mediator.Object);
    }

    [Test]
    public async Task GetAccountsAsync_WhenCalled_ShouldSendGetAccountsQueryOfTheAccount()
    {
        // Arrange
        List<AccountDto> accounts = [new() { Id = "2" }];
        _fixture.Returns(accounts);

        // Act
        var result = await _operations.GetAccountsAsync(OperationsFixture.AccountId, CancellationToken.None);

        // Assert
        result.Should().BeSameAs(accounts);
        _fixture.ShouldHaveSent(new GetAccountsQuery(OperationsFixture.AccountId));
    }
}
