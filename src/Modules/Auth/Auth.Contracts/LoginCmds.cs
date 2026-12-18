using MediatR;

namespace Auth.Contracts;

public sealed record LoginCommand(string? Username, string? Password) : IRequest<AuthResult>;
public sealed record RegisterCommand(string? Username, string? Password, string? ZodiacSign = null,
    DateOnly? BirthDate = null, TimeOnly? BirthTime = null, string? BirthCity = null) : IRequest<AuthResult>;
public sealed record AuthUser(Guid Id, string Username, string ZodiacSign);
public sealed record AuthResult(string AccessToken, DateTimeOffset ExpiresAt, AuthUser User,
    string RefreshToken, DateTimeOffset RefreshExpiresAt);

public sealed record RefreshCommand(string? RefreshToken) : IRequest<AuthResult>;
public sealed record LogoutCommand(string? RefreshToken) : IRequest;
public sealed record UserRegisteredEvent(Guid UserId, DateOnly? BirthDate, TimeOnly? BirthTime, string? BirthCity) : INotification;
public sealed record SessionRevokedEvent(Guid SessionId) : INotification;
