using Chat.Application;

namespace Perry.Api.Chat;

// Only the isolated, auth-free demo can bypass the social match policy.
internal sealed class LocalChatPolicy : IChatPolicy
{
    public Task<Guid[]?> AllowedPeers(Guid actor, CancellationToken ct) =>
        Task.FromResult<Guid[]?>(LocalChatUsers.All.Where(u => u.Id != actor).Select(u => u.Id).ToArray());

    public Task<bool> CanRead(Guid actor, Guid peer, CancellationToken ct) => CanCreate(actor, peer, ct);

    public Task<bool> CanCreate(Guid actor, Guid peer, CancellationToken ct) =>
        Task.FromResult(actor != peer && LocalChatUsers.Contains(actor) && LocalChatUsers.Contains(peer));

    public Task<bool> CanSend(Guid actor, Guid peer, CancellationToken ct) => CanCreate(actor, peer, ct);
}
