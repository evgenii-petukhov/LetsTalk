using FluentValidation;
using LetsTalk.Server.Exceptions;

namespace LetsTalk.Server.API.Operations;

internal static class RequestValidation
{
    /// <summary>Throws what the REST error handling and the GraphQL error filter both turn into "invalid request".</summary>
    public static async Task ValidateAsync<T>(
        AbstractValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            throw new BadRequestException("Invalid request", result);
        }
    }
}
