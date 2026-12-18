using Chat.Application;
using Auth.Application;

namespace Perry.Api.Chat;

internal sealed class LocalChatPolicy(IHostEnvironment environment, IUserRepository? users = null) : IChatPolicy
{
    public async Task<bool> CanCreate(Guid actor, Guid peer, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!environment.IsDevelopment() || actor == peer) return false;
        if (users is null) return LocalChatUsers.Contains(actor) && LocalChatUsers.Contains(peer);
        return await users.FindById(actor, ct) is not null && await users.FindById(peer, ct) is not null;
    }

    public Task<bool> CanSend(Guid actor, Guid peer, CancellationToken ct) => CanCreate(actor, peer, ct);
}
