using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

/// <summary>A minimal client of the <c>graphql-transport-ws</c> protocol.</summary>
internal sealed class GraphQLSocket : IDisposable
{
    public const string Subscription =
        """
        subscription {
          notifications {
            __typename
            ... on Message {
              id text textHtml chatId isMine created emojisOnly emojiCount
              linkPreview { url } image { id fileStorageTypeId } imagePreview { id }
            }
            ... on LinkPreview { messageId chatId title imageUrl url }
            ... on ImagePreview { messageId id chatId width height fileStorageTypeId }
            ... on IncomingCall { callId offer chatId }
            ... on EstablishConnection { callId answer chatId }
          }
        }
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly WebSocket _socket;

    private GraphQLSocket(WebSocket socket) => _socket = socket;

    public static async Task<GraphQLSocket> OpenAsync(
        NotificationsTestHost host,
        string? cookieToken = null,
        string? origin = null)
    {
        var client = host.Server.CreateWebSocketClient();
        client.SubProtocols.Add("graphql-transport-ws");
        client.ConfigureRequest = request =>
        {
            if (cookieToken != null)
            {
                request.Headers.Cookie = $"auth-token={cookieToken}";
            }

            if (origin != null)
            {
                request.Headers.Origin = origin;
            }
        };

        using var cancellation = new CancellationTokenSource(Timeout);
        return new GraphQLSocket(await client.ConnectAsync(new Uri("ws://localhost/notifications"), cancellation.Token));
    }

    /// <summary>Sends <c>connection_init</c> and says whether the server accepted the connection.</summary>
    public async Task<bool> InitializeAsync(string? token = null)
    {
        await SendAsync(token == null
            ? new { type = "connection_init" }
            : (object)new { type = "connection_init", payload = new { token } });

        var answer = await ReceiveAsync();
        return answer?.GetProperty("type").GetString() == "connection_ack";
    }

    public Task SubscribeAsync(string query = Subscription) =>
        SendAsync(new { id = "1", type = "subscribe", payload = new { query } });

    /// <summary>The next protocol message other than a keep-alive, or null when the server closed.</summary>
    public async Task<JsonElement?> ReceiveAsync()
    {
        using var cancellation = new CancellationTokenSource(Timeout);
        var buffer = new byte[16 * 1024];

        while (true)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellation.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return null;
                }

                message.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            var json = JsonDocument.Parse(message.ToArray()).RootElement;
            if (json.GetProperty("type").GetString() is not ("ping" or "pong"))
            {
                return json;
            }
        }
    }

    /// <summary>The notification of the next <c>next</c> message.</summary>
    public async Task<JsonElement> ReceiveNotificationAsync()
    {
        var message = await ReceiveAsync() ?? throw new InvalidOperationException("The server closed the connection.");
        return message.GetProperty("payload").GetProperty("data").GetProperty("notifications");
    }

    /// <summary>Closes the socket the way a browser does when the tab is closed.</summary>
    public Task CloseAsync() => _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);

    private Task SendAsync(object message) => _socket.SendAsync(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message)),
        WebSocketMessageType.Text,
        endOfMessage: true,
        CancellationToken.None);

    public void Dispose() => _socket.Dispose();
}
