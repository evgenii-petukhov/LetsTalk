using FluentAssertions;

namespace LetsTalk.Server.Persistence.CosmosDB.Services.Tests;

[TestFixture]
public class CosmosDBAccountIdFormatTests
{
    [TestCase("0190a0b0c0d07e00a000000000000001", true)]
    [TestCase("507f1f77bcf86cd799439011", false)]
    [TestCase("44", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsValid_ShouldAcceptOnlyTheFormOfThisProvider(string? accountId, bool expected)
    {
        new CosmosDBAccountIdFormat().IsValid(accountId).Should().Be(expected);
    }
}
