namespace Chat.Application;

// Implement in the host: check matching, blocks, account status and other business rules.
public interface IChatPolicy
{
    Task<Guid[]?> AllowedPeers(Guid actor, CancellationToken ct) => Task.FromResult<Guid[]?>([]);
    Task<bool> CanRead(Guid actor, Guid peer, CancellationToken ct) => Task.FromResult(false);
    Task<bool> CanCreate(Guid actor, Guid peer, CancellationToken ct);
    Task<bool> CanSend(Guid actor, Guid peer, CancellationToken ct);
}
