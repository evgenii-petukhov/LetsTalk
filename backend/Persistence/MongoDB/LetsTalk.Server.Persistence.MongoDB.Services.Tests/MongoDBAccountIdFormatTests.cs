using FluentAssertions;

namespace LetsTalk.Server.Persistence.MongoDB.Services.Tests;

[TestFixture]
public class MongoDBAccountIdFormatTests
{
    [TestCase("507f1f77bcf86cd799439011", true)]
    [TestCase("0190a0b0c0d07e00a000000000000001", false)]
    [TestCase("44", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsValid_ShouldAcceptOnlyTheFormOfThisProvider(string? accountId, bool expected)
    {
        new MongoDBAccountIdFormat().IsValid(accountId).Should().Be(expected);
    }
}
