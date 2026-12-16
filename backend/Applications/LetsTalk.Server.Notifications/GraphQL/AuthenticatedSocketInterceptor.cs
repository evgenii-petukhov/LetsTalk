using System.Text.Json;
using Grpc.Core;
using HotChocolate.AspNetCore;
using HotChocolate.AspNetCore.Subscriptions;
using HotChocolate.AspNetCore.Subscriptions.Protocols;
using HotChocolate.Execution;
using LetsTalk.Server.Authentication.Client.Abstractions;
using LetsTalk.Server.Configuration.Models;
using LetsTalk.Server.Cors;
using LetsTalk.Server.GraphQL.Types.Notifications;
using LetsTalk.Server.Notifications.Abstractions;
using Microsoft.Extensions.Options;

namespace LetsTalk.Server.Notifications.GraphQL;

/// <summary>
/// Accepts a socket only for a signed-in account (spec 007, FR-006), with the rules of the SignalR hub.
/// - A session cookie counts only from a web app origin (WebSockets are not governed by CORS).
/// - A socket with a cookie is not offered the explicit token (the cookie says it is a browser).
/// - Unlike the hub, a socket without a credential is refused (it has no later call to sign in with).
/// - An accepted socket counts as a connection of its account until it closes, as a hub connection does (spec 011, FR-001).
/// </summary>
public sealed class AuthenticatedSocketInterceptor : DefaultSocketSessionInterceptor
{
    private const string SocketIdKey = "SocketId";

    public override async ValueTask<ConnectionStatus> OnConnectAsync(
        ISocketSession session,
        IOperationMessagePayload connectionInitMessage,
        CancellationToken cancellationToken = default)
    {
        var httpContext = session.Connection.HttpContext;
        var services = httpContext.RequestServices;
        var cookieName = services.GetRequiredService<IOptions<AuthCookieSettings>>().Value.Name;

        var token = httpContext.Request.Cookies[cookieName];
        if (string.IsNullOrEmpty(token))
        {
            token = ReadToken(connectionInitMessage);
        }
        else if (!services.GetRequiredService<AllowedOrigins>().Contains(httpContext.Request.Headers.Origin.ToString()))
        {
            return Reject();
        }

        var accountId = string.IsNullOrEmpty(token)
            ? null
            : await TryValidateAsync(services.GetRequiredService<IAuthenticationClient>(), token);
        if (accountId == null)
        {
            return Reject();
        }

        httpContext.Items[NotificationTopics.AccountId] = accountId;

        var socketId = Guid.NewGuid().ToString("N");
        httpContext.Items[SocketIdKey] = socketId;
        services.GetRequiredService<IConnectionManager>().AddConnectionId(accountId, socketId);

        return ConnectionStatus.Accept();
    }

    public override ValueTask OnCloseAsync(ISocketSession session, CancellationToken cancellationToken = default)
    {
        var httpContext = session.Connection.HttpContext;
        if (httpContext.Items.TryGetValue(SocketIdKey, out var socketId) && socketId is string id)
        {
            httpContext.RequestServices.GetRequiredService<IConnectionManager>().RemoveConnectionId(id);
        }

        return base.OnCloseAsync(session, cancellationToken);
    }

    public override ValueTask OnRequestAsync(
        ISocketSession session,
        string operationSessionId,
        OperationRequestBuilder requestBuilder,
        CancellationToken cancellationToken = default)
    {
        requestBuilder.SetGlobalState(
            NotificationTopics.AccountId,
            session.Connection.HttpContext.Items[NotificationTopics.AccountId]);

        return base.OnRequestAsync(session, operationSessionId, requestBuilder, cancellationToken);
    }

    private static ConnectionStatus Reject() => ConnectionStatus.Reject("Unauthorized");

    // An unreachable Authentication service refuses the socket too; the client reconnects later
    private static async Task<string?> TryValidateAsync(IAuthenticationClient authenticationClient, string token)
    {
        try
        {
            return await authenticationClient.ValidateJwtTokenAsync(token);
        }
        catch (RpcException)
        {
            return null;
        }
    }

    private static string? ReadToken(IOperationMessagePayload message) =>
        message.Payload is { ValueKind: JsonValueKind.Object } payload
        && payload.TryGetProperty("token", out var token)
        && token.ValueKind == JsonValueKind.String
            ? token.GetString()
            : null;
}
