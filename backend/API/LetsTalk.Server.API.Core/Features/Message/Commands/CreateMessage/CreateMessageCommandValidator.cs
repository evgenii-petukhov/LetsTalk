using FluentValidation;
using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.Persistence.AgnosticServices.Abstractions;

namespace LetsTalk.Server.API.Core.Features.Message.Commands.CreateMessage;

public class CreateMessageCommandValidator : AbstractValidator<CreateMessageCommand>
{
    private readonly IChatAgnosticService _chatAgnosticService;

    public CreateMessageCommandValidator(IChatAgnosticService chatAgnosticService)
    {
        RuleFor(model => model.ChatId)
            .MustAsync(IsSenderChatMemberAsync!)
            .WithMessage("Chat must exist");

        _chatAgnosticService = chatAgnosticService;
    }

    // Membership implies that the chat exists, so both cases get the same answer (spec 008, FR-003)
    private async Task<bool> IsSenderChatMemberAsync(
        CreateMessageCommand command,
        string chatId,
        CancellationToken cancellationToken)
    {
        return !string.IsNullOrWhiteSpace(chatId)
            && await _chatAgnosticService.IsAccountChatMemberAsync(chatId, command.SenderId!, cancellationToken);
    }
}
