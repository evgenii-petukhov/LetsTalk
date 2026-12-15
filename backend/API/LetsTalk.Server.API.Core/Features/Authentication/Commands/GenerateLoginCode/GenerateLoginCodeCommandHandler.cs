using LetsTalk.Server.API.Core.Commands;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Email;
using LetsTalk.Server.Models.Dtos;
using MediatR;
using System.Globalization;
using System.Text;

namespace LetsTalk.Server.API.Core.Features.Authentication.Commands.GenerateLoginCode;

public class GenerateLoginCodeCommandHandler(
    IAuthenticationClient authenticationClient,
    IEmailQueue emailQueue
) : IRequestHandler<GenerateLoginCodeCommand, GenerateLoginCodeResponseDto>
{
    private static readonly CompositeFormat PlainTextTemplate = CompositeFormat.Parse(Localization.LoginCodeEmailPlainText);
    private static readonly CompositeFormat HtmlTemplate = CompositeFormat.Parse(Localization.LoginCodeEmailHtml);

    private readonly IAuthenticationClient _authenticationClient = authenticationClient;
    private readonly IEmailQueue _emailQueue = emailQueue;

    public async Task<GenerateLoginCodeResponseDto> Handle(GenerateLoginCodeCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var (code, isCodeCreated, ttl) = await _authenticationClient.GenerateLoginCodeAsync(email);

        if (isCodeCreated)
        {
            var message = new EmailMessage(
                email,
                Localization.LoginCodeEmailSubject,
                string.Format(CultureInfo.InvariantCulture, PlainTextTemplate, code),
                string.Format(CultureInfo.InvariantCulture, HtmlTemplate, code));

            try
            {
                await _emailQueue.EnqueueAsync(message, cancellationToken);
            }
            catch (EmailQueueFullException ex)
            {
                // A 503 the user can retry, instead of a 500 with a stack trace (spec 010, FR-005)
                throw new ServiceUnavailableException("The email could not be queued, try again later.", ex);
            }
        }

        return new GenerateLoginCodeResponseDto
        {
            CodeValidInSeconds = ttl
        };
    }
}
