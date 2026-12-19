using System.Threading.Channels;

namespace Perry.Api.Gateway;

internal sealed class WsConnection(Guid user, Guid? session)
{
    public Guid User { get; } = user;
    public Guid? Session { get; } = session;
    public Channel<object> Outgoing { get; } = Channel.CreateBounded<object>(
        new BoundedChannelOptions(64) { SingleReader = true });
    public CancellationTokenSource Stop { get; } = new();

    public void Enqueue(object frame)
    {
        // A slow tab must not block other tabs or the outbox dispatcher.
        if (!Outgoing.Writer.TryWrite(frame)) _ = Stop.CancelAsync();
    }
}

internal sealed class WsConnectionManager : INotifier
{
    private readonly Dictionary<Guid, HashSet<WsConnection>> users = new();
    private readonly Lock gate = new();

    private bool ready;

    // LISTEN has no replay. Clients must resubscribe and reload history after a gap.
    public void SetReady(bool value)
    {
        lock (gate)
        {
            ready = value;
            if (!ready)
                foreach (var set in users.Values)
                    foreach (var connection in set) _ = connection.Stop.CancelAsync();
        }
    }

    public bool TryAdd(WsConnection connection)
    {
        lock (gate)
        {
            if (!ready) return false;
            if (!users.TryGetValue(connection.User, out var set))
                users.Add(connection.User, set = []);
            set.Add(connection);
            return true;
        }
    }

    public void Remove(WsConnection connection)
    {
        lock (gate)
        {
            var set = users[connection.User];
            set.Remove(connection);
            if (set.Count == 0) users.Remove(connection.User);
        }
    }

    public void Disconnect(Guid session)
    {
        lock (gate)
            foreach (var connection in users.Values.SelectMany(set => set))
                if (connection.Session == session) _ = connection.Stop.CancelAsync();
    }

    public bool HasParticipants(Guid a, Guid b)
    {
        lock (gate) return users.ContainsKey(a) || users.ContainsKey(b);
    }

    public void Notify(Guid userId, string type, object payload)
    {
        lock (gate)
            if (users.TryGetValue(userId, out var set))
                foreach (var connection in set) connection.Enqueue(new { type, payload });
    }
}
