using FluentAssertions;
using LetsTalk.Server.Domain;
using LetsTalk.Server.Persistence.DatabaseContext;
using LetsTalk.Server.Persistence.EntityFramework.Repository;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;
using LetsTalk.Server.Persistence.EntityFramework.Tests.Models;
using LetsTalk.Server.Persistence.EntityFramework.Tests.TestData;
using LetsTalk.Server.Persistence.Enums;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.Tests;

/// <summary>The unread count of one chat (spec 011, FR-011) follows the rule of the chat list, limited to one chat.</summary>
[TestFixture]
public class ChatEntityFrameworkServiceUnreadCountIntegrationTests
{
    private LetsTalkDbContext _context;
    private ChatRepository _chatRepository;
    private ChatEntityFrameworkService _service;
    private Account _neil;
    private Account _bob;
    private Account _rick;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<LetsTalkDbContext>()
            .UseInMemoryDatabase("LetsTalkUnreadCount")
            .Options;

        _context = new LetsTalkDbContext(options);
        _context.Database.EnsureDeleted();
        _context.Database.EnsureCreated();

        _chatRepository = new ChatRepository(_context);
        _service = new ChatEntityFrameworkService(
            _chatRepository,
            Mock.Of<IChatMemberRepository>(),
            Mock.Of<IUnitOfWork>(),
            Mock.Of<AutoMapper.IMapper>(),
            TestIds.Codec);

        _neil = CreateAccount(Accounts.NeilJohnston);
        _bob = CreateAccount(Accounts.BobPettit);
        _rick = CreateAccount(Accounts.RickBarry);
        _context.Accounts.AddRange(_neil, _bob, _rick);
    }

    [TearDown]
    public void TearDown()
    {
        _chatRepository.Dispose();
        _context.Dispose();
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenNothingWasRead_ShouldCountTheMessagesOfOthers()
    {
        // Arrange
        var chat = new Chat([_neil.Id, _bob.Id]);
        _context.Chats.Add(chat);
        _context.Messages.AddRange(
            new Message(_neil.Id, chat.Id, "Hi Bob", "<p>Hi Bob</p>", false, 0),
            new Message(_bob.Id, chat.Id, "Hi Neil", "<p>Hi Neil</p>", false, 0),
            new Message(_bob.Id, chat.Id, "Fine", "<p>Fine</p>", false, 0));
        await _context.SaveChangesAsync();

        // Act
        var forNeil = await _service.GetUnreadCountAsync(TestIds.Chat(chat.Id), TestIds.Account(_neil.Id));
        var forBob = await _service.GetUnreadCountAsync(TestIds.Chat(chat.Id), TestIds.Account(_bob.Id));

        // Assert
        forNeil.Should().Be(2);
        forBob.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenSomeWereRead_ShouldCountOnlyTheLaterMessagesOfOthers()
    {
        // Arrange
        var chat = new Chat([_neil.Id, _bob.Id]);
        _context.Chats.Add(chat);
        var messages = new[]
        {
            new Message(_neil.Id, chat.Id, "Hi Bob", "<p>Hi Bob</p>", false, 0),
            new Message(_bob.Id, chat.Id, "Hi Neil", "<p>Hi Neil</p>", false, 0),
            new Message(_neil.Id, chat.Id, "How is it going?", "<p>How is it going?</p>", false, 0),
            new Message(_bob.Id, chat.Id, "Fine", "<p>Fine</p>", false, 0),
            new Message(_bob.Id, chat.Id, "Thanks", "<p>Thanks</p>", false, 0)
        };
        _context.Messages.AddRange(messages);
        _context.ChatMessageStatuses.AddRange(
            new ChatMessageStatus(chat.Id, _neil.Id, messages[1].Id),
            new ChatMessageStatus(chat.Id, _neil.Id, messages[3].Id));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetUnreadCountAsync(TestIds.Chat(chat.Id), TestIds.Account(_neil.Id));

        // Assert
        result.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenTheLastMessageOfOthersWasRead_ShouldReturnZero()
    {
        // Arrange
        var chat = new Chat([_neil.Id, _rick.Id]);
        _context.Chats.Add(chat);
        var messages = new[]
        {
            new Message(_rick.Id, chat.Id, "Hi Neil", "<p>Hi Neil</p>", false, 0),
            new Message(_neil.Id, chat.Id, "What's up?", "<p>What's up?</p>", false, 0)
        };
        _context.Messages.AddRange(messages);
        _context.ChatMessageStatuses.Add(new ChatMessageStatus(chat.Id, _neil.Id, messages[0].Id));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetUnreadCountAsync(TestIds.Chat(chat.Id), TestIds.Account(_neil.Id));

        // Assert
        result.Should().Be(0);
    }

    [Test]
    public async Task GetUnreadCountAsync_ShouldIgnoreTheMessagesAndTheReadStateOfOtherChats()
    {
        // Arrange
        var neilWithBob = new Chat([_neil.Id, _bob.Id]);
        var neilWithRick = new Chat([_neil.Id, _rick.Id]);
        _context.Chats.AddRange(neilWithBob, neilWithRick);
        var bobMessage = new Message(_bob.Id, neilWithBob.Id, "Hi Neil", "<p>Hi Neil</p>", false, 0);
        var rickMessage = new Message(_rick.Id, neilWithRick.Id, "Hi Neil", "<p>Hi Neil</p>", false, 0);
        _context.Messages.AddRange(bobMessage, rickMessage);
        await _context.SaveChangesAsync();
        _context.ChatMessageStatuses.Add(new ChatMessageStatus(neilWithRick.Id, _neil.Id, rickMessage.Id));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetUnreadCountAsync(TestIds.Chat(neilWithBob.Id), TestIds.Account(_neil.Id));

        // Assert
        result.Should().Be(1);
    }

    [Test]
    public async Task GetUnreadCountAsync_WhenTheChatHasNoMessages_ShouldReturnZero()
    {
        // Arrange
        var chat = new Chat([_neil.Id, _bob.Id]);
        _context.Chats.Add(chat);
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.GetUnreadCountAsync(TestIds.Chat(chat.Id), TestIds.Account(_neil.Id));

        // Assert
        result.Should().Be(0);
    }

    private static Account CreateAccount(AccountModel accountModel)
    {
        var account = new Account((int)AccountTypes.Email, accountModel.Email!);
        account.UpdateProfile(accountModel.FirstName!, accountModel.LastName!);

        return account;
    }
}
