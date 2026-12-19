using MediatR;

namespace Auth.Contracts;

public sealed record LoginCommand(string? Username, string? Password) : IRequest<AuthResult>;
public sealed record RegisterCommand(string? Username, string? Password, string? Email, DateOnly? BirthDate,
    string? ZodiacSign = null, TimeOnly? BirthTime = null, string? BirthCity = null,
    double? BirthLatitude = null, double? BirthLongitude = null, int? BirthUtcOffsetMinutes = null) : IRequest<AuthResult>;
public sealed record AuthUser(Guid Id, string Username, string ZodiacSign, NatalChartDto? NatalChart, string? Email);
public sealed record PlanetPositionDto(string Body, double Longitude, string Sign, bool Retrograde);
public sealed record NatalChartDto(string SunSign, string? MoonSign, string? AscendantSign,
    PlanetPositionDto[] Planets, DateTime BirthUtc, bool Approximate);
public sealed record AuthResult(string AccessToken, DateTimeOffset ExpiresAt, AuthUser User,
    string RefreshToken, DateTimeOffset RefreshExpiresAt);

public sealed record RefreshCommand(string? RefreshToken) : IRequest<AuthResult>;
public sealed record LogoutCommand(string? RefreshToken) : IRequest;
public sealed record UserRegisteredEvent(Guid UserId, DateOnly? BirthDate, TimeOnly? BirthTime, string? BirthCity) : INotification;
public sealed record SessionRevokedEvent(Guid SessionId) : INotification;
