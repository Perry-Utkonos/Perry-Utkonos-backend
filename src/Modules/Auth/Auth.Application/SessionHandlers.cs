using Auth.Contracts;
using Auth.Domain;
using MediatR;

namespace Auth.Application;

public interface IAuthSessions
{
    Task<AuthResult> Start(User user, bool register, CancellationToken ct);
    Task<AuthResult> Refresh(string? token, CancellationToken ct);
    Task Logout(string? token, CancellationToken ct);
    Task<bool> IsActive(Guid sessionId, Guid userId, CancellationToken ct);
}

public sealed class RefreshHandler(IAuthSessions sessions) : IRequestHandler<RefreshCommand, AuthResult>
{
    public Task<AuthResult> Handle(RefreshCommand request, CancellationToken ct) =>
        sessions.Refresh(request.RefreshToken, ct);
}

public sealed class LogoutHandler(IAuthSessions sessions) : IRequestHandler<LogoutCommand>
{
    public Task Handle(LogoutCommand request, CancellationToken ct) =>
        sessions.Logout(request.RefreshToken, ct);
}
