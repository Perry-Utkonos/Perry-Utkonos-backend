using Auth.Contracts;
using Auth.Domain;
using MediatR;

namespace Auth.Application;

public sealed class RegisterHandler(IPasswordService passwords, IAuthSessions sessions)
    : IRequestHandler<RegisterCommand, AuthResult>
{
    public async Task<AuthResult> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var username = AuthValidation.Username(request.Username);
        var password = AuthValidation.Password(request.Password, registration: true);
        var city = request.BirthCity?.Trim();
        if (city?.Length > 120 || city?.Any(char.IsControl) == true ||
            request.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow) ||
            (request.BirthTime.HasValue && !request.BirthDate.HasValue))
            throw new AuthException(400, "Проверьте дату, время и город рождения.");
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            NormalizedUsername = username.ToUpperInvariant(),
            BirthCity = string.IsNullOrEmpty(city) ? null : city,
            BirthDate = request.BirthDate,
            BirthTime = request.BirthTime,
            ZodiacSign = AuthValidation.ZodiacSign(request.ZodiacSign)
        };
        user.PasswordHash = passwords.Hash(user, password);
        return await sessions.Start(user, true, cancellationToken);
    }
}
