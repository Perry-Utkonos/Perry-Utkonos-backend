using Auth.Contracts;
using Chat.Contracts;
using MediatR;
using Chat.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Perry.Api.Gateway;

public interface INotifier
{
    void Notify(Guid userId, string type, object payload);
}

// The scoped context belongs to ChatDispatcher. PostgreSQL publishes only after its outbox commit.
internal sealed class MessageSentHandler(IServiceProvider services) : INotificationHandler<MessageSentEvent>
{
    public Task Handle(MessageSentEvent e, CancellationToken ct) =>
        services.GetRequiredService<ChatDbContext>().Database.ExecuteSqlAsync($"""
            SELECT pg_notify('perry_events_v1', 'message:' || {e.EventId}::text || ':' || {e.Message.Id}::text ||
                ':' || {e.Message.SenderId}::text || ':' || {e.RecipientId}::text)
            """, ct);
}

internal sealed class RevokeConnections(WsConnectionManager connections) : INotificationHandler<SessionRevokedEvent>
{
    public Task Handle(SessionRevokedEvent e, CancellationToken ct)
    {
        connections.Disconnect(e.SessionId);
        return Task.CompletedTask;
    }
}
