using System.Text.Json;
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
        var email = AuthValidation.Email(request.Email);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.BirthDate is not { } birthDate || birthDate.Year < 1900 || birthDate > today)
            throw new AuthException(400, "Укажите корректную дату рождения.");
        if (birthDate > today.AddYears(-18))
            throw new AuthException(400, "Регистрация доступна с 18 лет.");

        var city = request.BirthCity?.Trim();
        if (city?.Length > 120 || city?.Any(char.IsControl) == true)
            throw new AuthException(400, "Проверьте город рождения.");

        if ((request.BirthLatitude is { } latitude && (latitude < -90 || latitude > 90)) ||
            (request.BirthLongitude is { } longitude && (longitude < -180 || longitude > 180)) ||
            (request.BirthUtcOffsetMinutes is { } offsetMinutes && (offsetMinutes < -840 || offsetMinutes > 840)) ||
            request.BirthLatitude.HasValue != request.BirthLongitude.HasValue)
            throw new AuthException(400, "Проверьте координаты и часовой пояс места рождения.");

        var zodiacSign = AuthValidation.ZodiacSign(request.ZodiacSign);
        var offset = request.BirthUtcOffsetMinutes ?? 0;
        var time = request.BirthTime ?? new TimeOnly(12, 0);
        var local = birthDate.ToDateTime(time, DateTimeKind.Unspecified);
        var birthUtc = DateTime.SpecifyKind(local.AddMinutes(-offset), DateTimeKind.Utc);
        var approximate = request.BirthTime is null || request.BirthUtcOffsetMinutes is null ||
                          request.BirthLatitude is null || request.BirthLongitude is null;
        var natalChart = NatalChartCalculator.Compute(birthUtc, request.BirthLatitude, request.BirthLongitude, approximate);
        if (zodiacSign.Length == 0)
            zodiacSign = NatalChartCalculator.SignFromDate(birthDate);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            NormalizedUsername = username.ToUpperInvariant(),
            BirthCity = string.IsNullOrEmpty(city) ? null : city,
            BirthDate = request.BirthDate,
            BirthTime = request.BirthTime,
            BirthLatitude = request.BirthLatitude,
            BirthLongitude = request.BirthLongitude,
            BirthUtcOffsetMinutes = request.BirthUtcOffsetMinutes,
            NatalChart = JsonSerializer.Serialize(natalChart, JsonSerializerOptions.Web),
            ZodiacSign = zodiacSign
        };
        user.PasswordHash = passwords.Hash(user, password);
        return await sessions.Start(user, true, cancellationToken);
    }
}
