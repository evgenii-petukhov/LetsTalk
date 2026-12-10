using HotChocolate;
using HotChocolate.AspNetCore;
using HotChocolate.Execution;
using LetsTalk.Server.GraphQL.Types.API;

namespace LetsTalk.Server.API.GraphQL;

/// <summary>
/// Refuses every operation without a signed-in account before anything runs (spec 007, FR-007),
/// so a client may safely repeat the request after renewing the session.
/// The account is the one that <c>JwtMiddleware</c> found.
/// </summary>
public sealed class AuthenticatedRequestInterceptor : DefaultHttpRequestInterceptor
{
    public override ValueTask OnCreateAsync(
        HttpContext context,
        IRequestExecutor requestExecutor,
        OperationRequestBuilder requestBuilder,
        CancellationToken cancellationToken)
    {
        if (context.Items["AccountId"] is not string accountId)
        {
            throw new GraphQLException(ErrorBuilder.New()
                .SetMessage("Unauthorized")
                .SetCode(GraphQLErrorCodes.Unauthenticated)
                .Build());
        }

        requestBuilder.SetGlobalState(GraphQLStateKeys.AccountId, accountId);

        return base.OnCreateAsync(context, requestExecutor, requestBuilder, cancellationToken);
    }
}
