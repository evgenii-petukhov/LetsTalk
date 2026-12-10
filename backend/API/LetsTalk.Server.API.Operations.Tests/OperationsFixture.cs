using AutoMapper;
using LetsTalk.Server.API.Core.MappingProfiles;
using LetsTalk.Server.API.Models.Message;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Exceptions;
using LetsTalk.Server.SignPackage.Abstractions;
using LetsTalk.Server.SignPackage.Models;
using LetsTalk.Server.Telemetry.Models;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace LetsTalk.Server.API.Operations.Tests;

/// <summary>
/// The collaborators of the operations: a mediator that records what is sent, the real AutoMapper profiles,
/// and a signature check that accepts one signature.
/// </summary>
internal sealed class OperationsFixture
{
    public const string AccountId = "account-1";
    public const string ChatId = "chat-1";
    public const string CallId = "call-1";
    public const string ValidSignature = "valid-signature";
    public const int MessagesPerPage = 7;

    public OperationsFixture()
    {
        Mapper = new ServiceCollection()
            .AddLogging()
            .AddAutoMapper(_ => { }, typeof(MessageProfile).Assembly)
            .BuildServiceProvider()
            .GetRequiredService<IMapper>();

        var signPackageService = new Mock<ISignPackageService>();
        signPackageService
            .Setup(x => x.Validate(It.IsAny<ISignable>()))
            .Returns((ISignable signable) => signable.Signature == ValidSignature);
        SignPackageService = signPackageService.Object;
    }

    public Mock<IMediator> Mediator { get; } = new();

    public List<object> Sent { get; } = [];

    public IMapper Mapper { get; }

    public ISignPackageService SignPackageService { get; }

    public IOptions<MessagingSettings> MessagingSettings { get; } =
        Options.Create(new MessagingSettings { MessagesPerPage = MessagesPerPage });

    public static ImageRequestModel Image(string signature) => new()
    {
        Id = "image-1",
        Width = 10,
        Height = 20,
        ImageFormat = 1,
        FileStorageTypeId = 2,
        Signature = signature
    };

    public static ConnectionDiagnostics Diagnostics() => new() { ConnectionState = "connected", Browser = "Firefox" };

    public void Returns<TResponse>(TResponse response) =>
        Mediator
            .Setup(x => x.Send(It.IsAny<IRequest<TResponse>>(), It.IsAny<CancellationToken>()))
            .Callback((IRequest<TResponse> request, CancellationToken _) => Sent.Add(request))
            .ReturnsAsync(response);

    public void ShouldHaveSent<TRequest>(TRequest expected)
        where TRequest : class =>
        Sent.Should().ContainSingle()
            .Which.Should().BeOfType<TRequest>()
            .Which.Should().BeEquivalentTo(expected);

    public async Task ShouldRejectAsync(Func<Task> act, string field)
    {
        var exception = (await act.Should().ThrowAsync<BadRequestException>()).Which;

        exception.ValidationErrors.Should().ContainKey(field);
        Mediator.Invocations.Should().BeEmpty();
    }
}
