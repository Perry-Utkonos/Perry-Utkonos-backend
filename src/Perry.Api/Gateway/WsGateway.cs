using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using Auth.Application;
using Chat.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Perry.Api.Gateway;

internal static class WsGateway
{
    internal static Guid UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            && id != Guid.Empty ? id : throw new ChatException(401, "Нужна авторизация с UUID пользователя");

    public static Task ReadAccessToken(MessageReceivedContext context)
    {
        if (context.Request.Path == "/ws" && context.HttpContext.WebSockets.IsWebSocketRequest &&
            context.Request.Query.TryGetValue("access_token", out var token))
            context.Token = token.ToString();
        return Task.CompletedTask;
    }

    public static void MapWsGateway(this WebApplication app) =>
        app.MapGet("/ws", Run).RequireAuthorization().ExcludeFromDescription();

    private static async Task Run(HttpContext http, WsConnectionManager manager, IServiceScopeFactory scopes,
        IHostApplicationLifetime lifetime, ILogger<WsConnectionManager> log)
    {
        if (!http.WebSockets.IsWebSocketRequest)
        {
            http.Response.StatusCode = 400;
            return;
        }
        var request = http.Request;
        if (request.Headers.TryGetValue("Origin", out var origin) &&
            (!Uri.TryCreate(origin.ToString(), UriKind.Absolute, out var originUri) ||
             !string.Equals(originUri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase)))
        {
            http.Response.StatusCode = 403;
            return;
        }
        Guid user;
        try { user = UserId(http.User); }
        catch (ChatException) { http.Response.StatusCode = 401; return; }
        if (!long.TryParse(http.User.FindFirstValue("exp"), out var expires) ||
            expires <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            http.Response.StatusCode = 401;
            return;
        }

        Guid? session = Guid.TryParse(http.User.FindFirstValue("sid"), out var sid) ? sid : null;
        using var socket = await http.WebSockets.AcceptWebSocketAsync();
        var connection = new WsConnection(user, session);
        using var stop = connection.Stop;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            http.RequestAborted, lifetime.ApplicationStopping, stop.Token);
        var remaining = DateTimeOffset.FromUnixTimeSeconds(expires) - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero) return;
        linked.CancelAfter(remaining);
        var ct = linked.Token;
        if (!manager.TryAdd(connection)) return;
        try
        {
            // Close the race between the JWT check, logout and adding this connection.
            if (session.HasValue && http.RequestServices.GetService<IAuthSessions>() is { } sessions &&
                !await sessions.IsActive(session.Value, user, ct)) return;
            var writer = Write(socket, connection, ct);
            var reader = Read(socket, connection, scopes, log, ct);
            var first = await Task.WhenAny(reader, writer);
            if (first == reader && reader.IsCompletedSuccessfully)
                connection.Outgoing.Writer.TryComplete();
            else
                linked.Cancel();
            await Task.WhenAll(reader, writer);
            if (socket.State == WebSocketState.CloseReceived)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (WebSocketException) { /* Network disconnect. History is available on reconnect. */ }
        finally
        {
            manager.Remove(connection);
            connection.Outgoing.Writer.TryComplete();
        }
    }

    private static async Task Write(WebSocket socket, WsConnection connection, CancellationToken ct)
    {
        await foreach (var frame in connection.Outgoing.Reader.ReadAllAsync(ct))
        {
            if (socket.State != WebSocketState.Open) return;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(frame, JsonSerializerOptions.Web);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, timeout.Token);
        }
    }

    private static async Task Read(WebSocket socket, WsConnection connection, IServiceScopeFactory scopes,
        ILogger log, CancellationToken ct)
    {
        using var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 120, Window = TimeSpan.FromSeconds(10), QueueLimit = 0
        });
        var buffer = new byte[32 * 1024];
        while (!ct.IsCancellationRequested)
        {
            var size = 0;
            ValueWebSocketReceiveResult result;
            do
            {
                if (size == buffer.Length) { connection.Stop.Cancel(); return; }
                result = await socket.ReceiveAsync(buffer.AsMemory(size), ct);
                if (result.MessageType == WebSocketMessageType.Close) return;
                if (result.MessageType != WebSocketMessageType.Text) { connection.Stop.Cancel(); return; }
                size += result.Count;
            } while (!result.EndOfMessage);
            using var lease = limiter.AttemptAcquire();
            if (!lease.IsAcquired) { connection.Stop.Cancel(); return; }
            connection.Enqueue(await WsRouter.Route(buffer.AsMemory(0, size), connection.User, scopes, log, ct));
        }
    }
}
