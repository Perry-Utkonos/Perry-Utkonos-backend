using Auth.Contracts;
using Chat.Contracts;
using MediatR;

namespace Perry.Api.Gateway;

public interface INotifier
{
    void Notify(Guid userId, string type, object payload);
}

internal sealed class MessageSentHandler(INotifier notifier) : INotificationHandler<MessageSentEvent>
{
    public Task Handle(MessageSentEvent e, CancellationToken ct)
    {
        var payload = new { e.EventId, e.Message };
        notifier.Notify(e.Message.SenderId, "chat.message.sent", payload);
        notifier.Notify(e.RecipientId, "chat.message.sent", payload);
        return Task.CompletedTask;
    }
}

internal sealed class RevokeConnections(WsConnectionManager connections) : INotificationHandler<SessionRevokedEvent>
{
    public Task Handle(SessionRevokedEvent e, CancellationToken ct)
    {
        connections.Disconnect(e.SessionId);
        return Task.CompletedTask;
    }
}
