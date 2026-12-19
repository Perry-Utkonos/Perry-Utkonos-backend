using System.Threading.Channels;
using Chat.Application;
using Chat.Infrastructure;
using Matching.Application;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Perry.Api.Gateway;

// One dedicated, unpooled LISTEN connection per API. No tokens, profile data or message bodies on the channel.
internal sealed class PostgresEvents(IConfiguration config, IServiceScopeFactory scopes,
    WsConnectionManager sockets, ILogger<PostgresEvents> log) : BackgroundService
{
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async Task StartAsync(CancellationToken ct)
    {
        await base.StartAsync(ct);
        await started.Task.WaitAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var connection = new NpgsqlConnectionStringBuilder(config.GetConnectionString("Chat"))
                {
                    Pooling = false, Multiplexing = false, KeepAlive = 10, ApplicationName = "Perry.Events"
                };
                await using var db = new NpgsqlConnection(connection.ConnectionString);
                using var session = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var pending = Channel.CreateBounded<string>(new BoundedChannelOptions(512)
                    { SingleReader = true, SingleWriter = true });
                db.Notification += (_, e) =>
                {
                    // Revocations must not wait behind queries for message bodies.
                    if (e.Payload.StartsWith("revoke:", StringComparison.Ordinal))
                    {
                        if (Guid.TryParse(e.Payload.AsSpan(7), out var sid)) sockets.Disconnect(sid);
                    }
                    else if (!pending.Writer.TryWrite(e.Payload))
                        session.Cancel(); // On overflow force a history resync rather than silently dropping data.
                };
                await db.OpenAsync(ct);
                await using var subscribe = new NpgsqlCommand("LISTEN perry_events_v1", db);
                await subscribe.ExecuteNonQueryAsync(ct);
                sockets.SetReady(true);
                started.TrySetResult();
                log.LogInformation("Listening for PostgreSQL events");
                var receive = Receive(db, session.Token);
                var deliver = Deliver(pending.Reader, session.Token);
                await Task.WhenAny(receive, deliver);
                sockets.SetReady(false);
                await session.CancelAsync();
                await Task.WhenAll(receive, deliver);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                if (started.TrySetException(ex)) return;
                log.LogWarning(ex, "Event stream interrupted. Reconnecting and resyncing WebSockets");
            }
            finally { sockets.SetReady(false); }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }

    private static async Task Receive(NpgsqlConnection connection, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested) await connection.WaitAsync(ct);
    }

    private async Task Deliver(ChannelReader<string> reader, CancellationToken ct)
    {
        await foreach (var payload in reader.ReadAllAsync(ct))
            await Dispatch(payload, ct);
    }

    private async Task Dispatch(string payload, CancellationToken ct)
    {
        // Routing IDs are only hints. Re-read membership and permissions from PostgreSQL.
        var parts = payload.Split(':', 6);
        if (parts.Length is not (4 or 5) || !Guid.TryParse(parts[1], out var id) ||
            !Guid.TryParse(parts[^2], out var first) || !Guid.TryParse(parts[^1], out var second) ||
            !sockets.HasParticipants(first, second)) return;

        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ChatDbContext>();
        var matches = services.GetService<IMatchingStore>();
        switch (parts[0])
        {
            case "message" when parts.Length == 5 && Guid.TryParse(parts[2], out var messageId):
                var message = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m =>
                    m.Id == messageId && db.Outbox.Any(e => e.Id == id && e.ConversationId == m.ConversationId
                        && e.ProcessedAt != null && e.ProcessedAt != DateTime.MinValue), ct);
                if (message is null) return;
                await SendToMembers(message.ConversationId, message.SenderId, "chat.message.sent",
                    new { eventId = id, message });
                break;
            case "read" when parts.Length == 4 && Guid.TryParse(parts[2], out var reader):
                var read = await db.Reads.AsNoTracking()
                    .SingleOrDefaultAsync(r => r.ConversationId == id && r.UserId == reader, ct);
                if (read is not null) await SendToMembers(id, reader, "chat.read", read);
                break;
            case "match" when matches is not null:
                var pair = await db.Database.SqlQuery<MatchedDialog>($"""
                    SELECT p."A", p."B", c."Id" AS "ConversationId"
                    FROM matching."Pairs" p JOIN chat."Conversations" c ON c."UserA"=p."A" AND c."UserB"=p."B"
                    WHERE p."MatchId"={id} AND NOT p."Pending"
                    """).SingleOrDefaultAsync(ct);
                if (pair is null) return;
                sockets.Notify(pair.A, "matching.created", new { matchId = id, peerId = pair.B, pair.ConversationId });
                sockets.Notify(pair.B, "matching.created", new { matchId = id, peerId = pair.A, pair.ConversationId });
                break;
            case "ended" when matches is not null && parts.Length == 4 &&
                Guid.TryParse(parts[2], out var a) && Guid.TryParse(parts[3], out var b):
                if (await db.Database.SqlQuery<bool>($"""
                    SELECT EXISTS(SELECT FROM matching."Pairs" WHERE "A"={a} AND "B"={b}
                        AND "MatchId" IS NULL) AS "Value"
                    """).SingleAsync(ct))
                {
                    sockets.Notify(a, "matching.ended", new { matchId = id, peerId = b });
                    sockets.Notify(b, "matching.ended", new { matchId = id, peerId = a });
                }
                break;
        }

        async Task SendToMembers(Guid dialog, Guid actor, string type, object data)
        {
            var c = await db.Conversations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == dialog, ct);
            if (c is null || actor != c.UserA && actor != c.UserB) return;
            var peer = actor == c.UserA ? c.UserB : c.UserA;
            if (!await services.GetRequiredService<IChatPolicy>().CanRead(actor, peer, ct)) return;
            sockets.Notify(actor, type, data);
            sockets.Notify(peer, type, data);
        }
    }

    private sealed record MatchedDialog(Guid A, Guid B, Guid ConversationId);
}
