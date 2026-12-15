using AutoMapper;
using FluentAssertions;
using LetsTalk.Server.Domain;
using LetsTalk.Server.Persistence.AgnosticServices.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.Persistence.EntityFramework.Services.Tests;

/// <summary>AutoMapper turns a number into text on its own, so every profile with an id is checked (spec 008, FR-006).</summary>
[TestFixture]
public class IdMappingTests
{
    private const int Id = 7;
    private const int SenderId = 8;
    private const int ChatId = 9;

    private ServiceProvider _provider = null!;
    private IMapper _mapper = null!;

    [SetUp]
    public void SetUp()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json"), optional: false)
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IEntityIdCodec>(TestIds.Codec);
        services.AddAutoMapper(
            cfg => cfg.LicenseKey = configuration.GetValue<string>("AutoMapper:LicenseKey"),
            typeof(EntityFrameworkMySqlServiceCollectionExtensions).Assembly);
        _provider = services.BuildServiceProvider();
        _mapper = _provider.GetRequiredService<IMapper>();
    }

    [TearDown]
    public void TearDown() => _provider.Dispose();

    [Test]
    public void Map_WhenSourceIsAccount_ShouldEncodeItsId()
    {
        var account = new Account(1, "a@b.c");
        SetId(account, Id);

        _mapper.Map<AccountServiceModel>(account).Id.Should().Be(TestIds.Account(Id));
        _mapper.Map<ProfileServiceModel>(account).Id.Should().Be(TestIds.Account(Id));
    }

    [Test]
    public void Map_WhenSourceIsChat_ShouldEncodeItsId()
    {
        var chat = new Chat([SenderId]);
        SetId(chat, ChatId);

        _mapper.Map<ChatServiceModel>(chat).Id.Should().Be(TestIds.Chat(ChatId));
    }

    [Test]
    public void Map_WhenSourceIsMessage_ShouldEncodeEveryId()
    {
        var message = new Message(SenderId, ChatId, "text", "<p>text</p>", false, 0);
        SetId(message, Id);

        var model = _mapper.Map<MessageServiceModel>(message);

        model.Id.Should().Be(TestIds.Message(Id));
        model.SenderId.Should().Be(TestIds.Account(SenderId));
        model.ChatId.Should().Be(TestIds.Chat(ChatId));
    }

    private static void SetId(BaseEntity entity, int id) =>
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(entity, id);
}
