using AutoMapper;
using FluentAssertions;
using LetsTalk.Server.Domain;
using LetsTalk.Server.Persistence.EntityFramework.Repository.Abstractions;
using Moq;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.Tests;

[TestFixture]
public class ChatEntityFrameworkServiceTests
{
    private Mock<IChatRepository> _mockChatRepository;
    private Mock<IChatMemberRepository> _mockChatMemberRepository;
    private Mock<IUnitOfWork> _mockUnitOfWork;
    private Mock<IMapper> _mockMapper;
    private ChatEntityFrameworkService _service;

    [SetUp]
    public void SetUp()
    {
        _mockChatRepository = new Mock<IChatRepository>();
        _mockChatMemberRepository = new Mock<IChatMemberRepository>();
        _mockUnitOfWork = new Mock<IUnitOfWork>();
        _mockMapper = new Mock<IMapper>();

        _service = new ChatEntityFrameworkService(
            _mockChatRepository.Object,
            _mockChatMemberRepository.Object,
            _mockUnitOfWork.Object,
            _mockMapper.Object,
            TestIds.Codec);
    }

    [TestFixture]
    public class GetChatMemberAccountIdsAsyncTests : ChatEntityFrameworkServiceTests
    {
        [Test]
        public async Task GetChatMemberAccountIdsAsync_WithValidChatId_ShouldReturnAccountIds()
        {
            // Arrange
            var chatId = TestIds.Chat(123);
            const int chatIdAsInt = 123;
            var accountIds = new List<int> { 1, 2, 3 };
            var expectedResult = new List<string> { TestIds.Account(1), TestIds.Account(2), TestIds.Account(3) };

            _mockChatMemberRepository
                .Setup(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(accountIds);

            // Act
            var result = await _service.GetChatMemberAccountIdsAsync(chatId);

            // Assert
            result.Should().BeEquivalentTo(expectedResult);
            _mockChatMemberRepository.Verify(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetChatMemberAccountIdsAsync_WithEmptyResult_ShouldReturnEmptyList()
        {
            // Arrange
            var chatId = TestIds.Chat(456);
            const int chatIdAsInt = 456;
            var accountIds = new List<int>();

            _mockChatMemberRepository
                .Setup(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(accountIds);

            // Act
            var result = await _service.GetChatMemberAccountIdsAsync(chatId);

            // Assert
            result.Should().BeEmpty();
            _mockChatMemberRepository.Verify(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetChatMemberAccountIdsAsync_WithCancellationToken_ShouldPassTokenToRepository()
        {
            // Arrange
            var chatId = TestIds.Chat(789);
            const int chatIdAsInt = 789;
            var cancellationToken = new CancellationToken();
            var accountIds = new List<int> { 10, 20 };

            _mockChatMemberRepository
                .Setup(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, cancellationToken))
                .ReturnsAsync(accountIds);

            // Act
            await _service.GetChatMemberAccountIdsAsync(chatId, cancellationToken);

            // Assert
            _mockChatMemberRepository.Verify(x => x.GetChatMemberAccountIdsAsync(chatIdAsInt, cancellationToken), Times.Once);
        }

        [Test]
        public async Task GetChatMemberAccountIdsAsync_WithInvalidChatId_ShouldReturnEmptyList()
        {
            // Act
            var result = await _service.GetChatMemberAccountIdsAsync("123");

            // Assert
            result.Should().BeEmpty();
        }
    }

    [TestFixture]
    public class GetAccountIdsInIndividualChatsAsyncTests : ChatEntityFrameworkServiceTests
    {
        [Test]
        public async Task GetAccountIdsInIndividualChatsAsync_WithValidAccountId_ShouldReturnAccountIds()
        {
            // Arrange
            var accountId = TestIds.Account(100);
            const int accountIdAsInt = 100;
            var accountIds = new List<int> { 200, 300, 400 };
            var expectedResult = new List<string> { TestIds.Account(200), TestIds.Account(300), TestIds.Account(400) };

            _mockChatRepository
                .Setup(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(accountIds);

            // Act
            var result = await _service.GetAccountIdsInIndividualChatsAsync(accountId);

            // Assert
            result.Should().BeEquivalentTo(expectedResult);
            _mockChatRepository.Verify(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetAccountIdsInIndividualChatsAsync_WithEmptyResult_ShouldReturnEmptyList()
        {
            // Arrange
            var accountId = TestIds.Account(500);
            const int accountIdAsInt = 500;
            var accountIds = new List<int>();

            _mockChatRepository
                .Setup(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(accountIds);

            // Act
            var result = await _service.GetAccountIdsInIndividualChatsAsync(accountId);

            // Assert
            result.Should().BeEmpty();
            _mockChatRepository.Verify(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetAccountIdsInIndividualChatsAsync_WithCancellationToken_ShouldPassTokenToRepository()
        {
            // Arrange
            var accountId = TestIds.Account(600);
            const int accountIdAsInt = 600;
            var cancellationToken = new CancellationToken();
            var accountIds = new List<int> { 700, 800 };

            _mockChatRepository
                .Setup(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, cancellationToken))
                .ReturnsAsync(accountIds);

            // Act
            await _service.GetAccountIdsInIndividualChatsAsync(accountId, cancellationToken);

            // Assert
            _mockChatRepository.Verify(x => x.GetAccountIdsInIndividualChatsAsync(accountIdAsInt, cancellationToken), Times.Once);
        }

        [Test]
        public async Task GetAccountIdsInIndividualChatsAsync_WithInvalidAccountId_ShouldThrowFormatException()
        {
            // Arrange
            const string invalidAccountId = "not-a-number";

            // Act & Assert
            var act = async () => await _service.GetAccountIdsInIndividualChatsAsync(invalidAccountId);
            await act.Should().ThrowAsync<FormatException>();
        }
    }

    [TestFixture]
    public class IsChatIdValidAsyncTests : ChatEntityFrameworkServiceTests
    {
        [Test]
        public async Task IsChatIdValidAsync_WithValidChatId_ShouldReturnTrue()
        {
            // Arrange
            var chatId = TestIds.Chat(123);
            const int chatIdAsInt = 123;

            _mockChatRepository
                .Setup(x => x.IsChatIdValidAsync(chatIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            // Act
            var result = await _service.IsChatIdValidAsync(chatId);

            // Assert
            result.Should().BeTrue();
            _mockChatRepository.Verify(x => x.IsChatIdValidAsync(chatIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task IsChatIdValidAsync_WithInvalidChatId_ShouldReturnFalse()
        {
            // Arrange
            var chatId = TestIds.Chat(999);
            const int chatIdAsInt = 999;

            _mockChatRepository
                .Setup(x => x.IsChatIdValidAsync(chatIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            // Act
            var result = await _service.IsChatIdValidAsync(chatId);

            // Assert
            result.Should().BeFalse();
            _mockChatRepository.Verify(x => x.IsChatIdValidAsync(chatIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task IsChatIdValidAsync_WithCancellationToken_ShouldPassTokenToRepository()
        {
            // Arrange
            var chatId = TestIds.Chat(456);
            const int chatIdAsInt = 456;
            var cancellationToken = new CancellationToken();

            _mockChatRepository
                .Setup(x => x.IsChatIdValidAsync(chatIdAsInt, cancellationToken))
                .ReturnsAsync(true);

            // Act
            await _service.IsChatIdValidAsync(chatId, cancellationToken);

            // Assert
            _mockChatRepository.Verify(x => x.IsChatIdValidAsync(chatIdAsInt, cancellationToken), Times.Once);
        }

        [Test]
        public async Task IsChatIdValidAsync_WithInvalidIdFormat_ShouldReturnFalse()
        {
            // Act
            var result = await _service.IsChatIdValidAsync("44");

            // Assert
            result.Should().BeFalse();
        }
    }

    [TestFixture]
    public class CreateIndividualChatAsyncTests : ChatEntityFrameworkServiceTests
    {
        [Test]
        public async Task CreateIndividualChatAsync_WhenChatDoesNotExist_ShouldCreateNewChatAndReturnId()
        {
            // Arrange
            var accountIds = new List<string> { TestIds.Account(100), TestIds.Account(200) };
            var accountIdsAsInt = new List<int> { 100, 200 };
            var newChat = new Chat(accountIdsAsInt);

            _mockChatRepository
                .Setup(x => x.GetIndividualChatByAccountIdsAsync(
                    It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((Chat)null!);

            _mockChatRepository
                .Setup(x => x.CreateAsync(It.IsAny<Chat>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            _mockUnitOfWork
                .Setup(x => x.SaveAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            // Act
            var result = await _service.CreateIndividualChatAsync(accountIds);

            // Assert
            result.Should().Be(TestIds.Chat(0)); // Default ID for new entity
            _mockChatRepository.Verify(x => x.GetIndividualChatByAccountIdsAsync(
                It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                It.IsAny<CancellationToken>()), Times.Once);
            _mockChatRepository.Verify(x => x.CreateAsync(It.IsAny<Chat>(), It.IsAny<CancellationToken>()), Times.Once);
            _mockUnitOfWork.Verify(x => x.SaveAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task CreateIndividualChatAsync_WhenChatExists_ShouldReturnExistingChatId()
        {
            // Arrange
            var accountIds = new List<string> { TestIds.Account(300), TestIds.Account(400) };
            var accountIdsAsInt = new List<int> { 300, 400 };
            
            // Use reflection to create a chat with a specific ID
            var existingChat = new Chat(accountIdsAsInt);
            var idProperty = typeof(BaseEntity).GetProperty("Id");
            idProperty!.SetValue(existingChat, 5);

            _mockChatRepository
                .Setup(x => x.GetIndividualChatByAccountIdsAsync(
                    It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(existingChat);

            // Act
            var result = await _service.CreateIndividualChatAsync(accountIds);

            // Assert
            result.Should().Be(TestIds.Chat(5));
            _mockChatRepository.Verify(x => x.GetIndividualChatByAccountIdsAsync(
                It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                It.IsAny<CancellationToken>()), Times.Once);
            _mockChatRepository.Verify(x => x.CreateAsync(It.IsAny<Chat>(), It.IsAny<CancellationToken>()), Times.Never);
            _mockUnitOfWork.Verify(x => x.SaveAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task CreateIndividualChatAsync_WithCancellationToken_ShouldPassTokenToAllMethods()
        {
            // Arrange
            var accountIds = new List<string> { TestIds.Account(500), TestIds.Account(600) };
            var accountIdsAsInt = new List<int> { 500, 600 };
            var cancellationToken = new CancellationToken();

            _mockChatRepository
                .Setup(x => x.GetIndividualChatByAccountIdsAsync(
                    It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                    cancellationToken))
                .ReturnsAsync((Chat)null!);

            _mockChatRepository
                .Setup(x => x.CreateAsync(It.IsAny<Chat>(), cancellationToken))
                .Returns(Task.CompletedTask);

            _mockUnitOfWork
                .Setup(x => x.SaveAsync(cancellationToken))
                .Returns(Task.CompletedTask);

            // Act
            await _service.CreateIndividualChatAsync(accountIds, cancellationToken);

            // Assert
            _mockChatRepository.Verify(x => x.GetIndividualChatByAccountIdsAsync(
                It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                cancellationToken), Times.Once);
            _mockChatRepository.Verify(x => x.CreateAsync(It.IsAny<Chat>(), cancellationToken), Times.Once);
            _mockUnitOfWork.Verify(x => x.SaveAsync(cancellationToken), Times.Once);
        }

        [Test]
        public async Task CreateIndividualChatAsync_WithInvalidAccountIds_ShouldThrowFormatException()
        {
            // Arrange
            var invalidAccountIds = new List<string> { "invalid", TestIds.Account(200) };

            // Act & Assert
            var act = async () => await _service.CreateIndividualChatAsync(invalidAccountIds);
            await act.Should().ThrowAsync<FormatException>();
        }

        [Test]
        public async Task CreateIndividualChatAsync_WithEmptyAccountIds_ShouldPassEmptyListToRepository()
        {
            // Arrange
            var accountIds = new List<string>();
            var accountIdsAsInt = new List<int>();

            _mockChatRepository
                .Setup(x => x.GetIndividualChatByAccountIdsAsync(
                    It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((Chat)null!);

            _mockChatRepository
                .Setup(x => x.CreateAsync(It.IsAny<Chat>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            _mockUnitOfWork
                .Setup(x => x.SaveAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            // Act
            var result = await _service.CreateIndividualChatAsync(accountIds);

            // Assert
            result.Should().Be(TestIds.Chat(0)); // Default ID for new entity
            _mockChatRepository.Verify(x => x.GetIndividualChatByAccountIdsAsync(
                It.Is<List<int>>(ids => ids.SequenceEqual(accountIdsAsInt)), 
                It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    [TestFixture]
    public class GetUnreadCountAsyncTests : ChatEntityFrameworkServiceTests
    {
        private const int ChatIdAsInt = 123;
        private const int AccountIdAsInt = 456;

        [Test]
        public async Task GetUnreadCountAsync_WithValidIds_ShouldReturnTheCountOfTheRepository()
        {
            // Arrange
            _mockChatRepository
                .Setup(x => x.GetUnreadCountAsync(ChatIdAsInt, AccountIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(3);

            // Act
            var result = await _service.GetUnreadCountAsync(TestIds.Chat(ChatIdAsInt), TestIds.Account(AccountIdAsInt));

            // Assert
            result.Should().Be(3);
            _mockChatRepository.Verify(x => x.GetUnreadCountAsync(ChatIdAsInt, AccountIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task GetUnreadCountAsync_WithCancellationToken_ShouldPassTokenToRepository()
        {
            // Arrange
            var cancellationToken = new CancellationToken();
            _mockChatRepository
                .Setup(x => x.GetUnreadCountAsync(ChatIdAsInt, AccountIdAsInt, cancellationToken))
                .ReturnsAsync(1);

            // Act
            await _service.GetUnreadCountAsync(TestIds.Chat(ChatIdAsInt), TestIds.Account(AccountIdAsInt), cancellationToken);

            // Assert
            _mockChatRepository.Verify(x => x.GetUnreadCountAsync(ChatIdAsInt, AccountIdAsInt, cancellationToken), Times.Once);
        }

        [TestCase("not-a-chat-id", false)]
        [TestCase("", false)]
        [TestCase("bad-account", true)]
        public async Task GetUnreadCountAsync_WithAnIdThatIsNotValid_ShouldReturnZeroWithoutCallingTheRepository(
            string? invalid, bool invalidAccount)
        {
            // Arrange
            var chatId = invalidAccount ? TestIds.Chat(ChatIdAsInt) : invalid!;
            var accountId = invalidAccount ? invalid! : TestIds.Account(AccountIdAsInt);

            // Act
            var result = await _service.GetUnreadCountAsync(chatId, accountId);

            // Assert
            result.Should().Be(0);
            _mockChatRepository.Verify(
                x => x.GetUnreadCountAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }

    [TestFixture]
    public class IsAccountChatMemberAsyncTests : ChatEntityFrameworkServiceTests
    {
        [Test]
        public async Task IsAccountChatMemberAsync_WhenAccountIsMember_ShouldReturnTrue()
        {
            // Arrange
            var chatId = TestIds.Chat(123);
            var accountId = TestIds.Account(456);
            const int chatIdAsInt = 123;
            const int accountIdAsInt = 456;

            _mockChatMemberRepository
                .Setup(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            // Act
            var result = await _service.IsAccountChatMemberAsync(chatId, accountId);

            // Assert
            result.Should().BeTrue();
            _mockChatMemberRepository.Verify(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task IsAccountChatMemberAsync_WhenAccountIsNotMember_ShouldReturnFalse()
        {
            // Arrange
            var chatId = TestIds.Chat(789);
            var accountId = TestIds.Account(101);
            const int chatIdAsInt = 789;
            const int accountIdAsInt = 101;

            _mockChatMemberRepository
                .Setup(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            // Act
            var result = await _service.IsAccountChatMemberAsync(chatId, accountId);

            // Assert
            result.Should().BeFalse();
            _mockChatMemberRepository.Verify(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task IsAccountChatMemberAsync_WithCancellationToken_ShouldPassTokenToRepository()
        {
            // Arrange
            var chatId = TestIds.Chat(111);
            var accountId = TestIds.Account(222);
            const int chatIdAsInt = 111;
            const int accountIdAsInt = 222;
            var cancellationToken = new CancellationToken();

            _mockChatMemberRepository
                .Setup(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, cancellationToken))
                .ReturnsAsync(true);

            // Act
            await _service.IsAccountChatMemberAsync(chatId, accountId, cancellationToken);

            // Assert
            _mockChatMemberRepository.Verify(x => x.IsAccountChatMemberAsync(chatIdAsInt, accountIdAsInt, cancellationToken), Times.Once);
        }

        [Test]
        public async Task IsAccountChatMemberAsync_WithInvalidChatId_ShouldReturnFalse()
        {
            // Act
            var result = await _service.IsAccountChatMemberAsync("invalid", TestIds.Account(123));

            // Assert
            result.Should().BeFalse();
        }

        [Test]
        public async Task IsAccountChatMemberAsync_WithInvalidAccountId_ShouldReturnFalse()
        {
            // Act
            var result = await _service.IsAccountChatMemberAsync(TestIds.Chat(123), "invalid");

            // Assert
            result.Should().BeFalse();
        }

        [Test]
        public async Task IsAccountChatMemberAsync_WithBothInvalidIds_ShouldReturnFalse()
        {
            // Act
            var result = await _service.IsAccountChatMemberAsync("invalid-chat", "invalid-account");

            // Assert
            result.Should().BeFalse();
        }
    }
}