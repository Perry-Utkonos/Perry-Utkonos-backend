using Auth.Domain;

namespace Auth.Application;

public interface IUserRepository
{
    Task<User?> FindByUsername(string normalizedUsername, CancellationToken ct);
    Task<User?> FindByEmail(string email, CancellationToken ct);
    Task<User?> FindById(Guid id, CancellationToken ct);
    Task<bool> TryCreate(User user, CancellationToken ct);
    Task<IReadOnlyList<User>> List(int limit, CancellationToken ct);
}

public interface IPasswordService
{
    string Hash(User user, string password);
    // A null user still performs a hash comparison to reduce username timing differences.
    bool Verify(User? user, string password);
}

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

public interface IAuthTokenIssuer
{
    IssuedToken Issue(Guid userId, string username, Guid? sessionId = null, DateTimeOffset? deadline = null);
}

public sealed class AuthException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
