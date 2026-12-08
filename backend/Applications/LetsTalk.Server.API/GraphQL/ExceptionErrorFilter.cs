using HotChocolate;
using HotChocolate.Execution;
using LetsTalk.Server.API.Middleware.Exceptions;
using LetsTalk.Server.Exceptions;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// Gives an error that comes from an exception the code that matches the REST status of the same exception
/// (spec 007, FR-008).
/// - An unexpected exception is logged (the response is a 200, so the request log does not show the failure).
/// - Its message is returned in Development only (it may describe the inside of the service).
/// - Errors without an exception keep their code (they describe the request document itself).
/// </summary>
public sealed partial class ExceptionErrorFilter(bool isDevelopment, ILogger logger) : IErrorFilter
{
    private const string UnexpectedMessage = "Unexpected error";

    public IError OnError(IError error) => error.Exception switch
    {
        null => error,
        BadRequestException badRequest => BadRequest(error, badRequest),
        NotFoundException notFound => With(error, GraphQLErrorCodes.NotFound, notFound.Message),
        ServiceUnavailableException unavailable => With(error, GraphQLErrorCodes.ServiceUnavailable, unavailable.Message),
        UnauthorizedAccessException unauthorized => With(error, GraphQLErrorCodes.Unauthenticated, unauthorized.Message),
        var unexpected => Unexpected(error, unexpected)
    };

    private static IError BadRequest(IError error, BadRequestException exception)
    {
        var builder = ErrorBuilder.FromError(error)
            .SetMessage(exception.Message)
            .SetCode(GraphQLErrorCodes.BadRequest)
            .SetException(null);

        if (exception.ValidationErrors != null)
        {
            builder.SetExtension("validationErrors", exception.ValidationErrors.ToDictionary(
                x => x.Key,
                x => (object?)x.Value.ToList()));
        }

        return builder.Build();
    }

    private IError Unexpected(IError error, Exception exception)
    {
        LogUnexpected(logger, exception);

        return With(error, GraphQLErrorCodes.Internal, isDevelopment ? exception.Message : UnexpectedMessage);
    }

    private static IError With(IError error, string code, string message) =>
        ErrorBuilder.FromError(error)
            .SetMessage(message)
            .SetCode(code)
            .SetException(null)
            .Build();

    [LoggerMessage(Level = LogLevel.Error, Message = "A GraphQL operation failed")]
    private static partial void LogUnexpected(ILogger logger, Exception exception);
}
