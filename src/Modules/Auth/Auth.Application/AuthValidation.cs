using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Auth.Application;

internal static partial class AuthValidation
{
    public static string Username(string? value)
    {
        var username = value?.Trim() ?? string.Empty;
        if (!UsernamePattern().IsMatch(username))
            throw new AuthException(400, "Имя пользователя: 3–32 символа, латинские буквы, цифры и подчёркивание.");
        return username;
    }

    public static string Email(string? value)
    {
        var email = value?.Trim() ?? string.Empty;
        if (email.Length is < 3 or > 254 || email.Any(char.IsWhiteSpace) || email.Any(char.IsControl) ||
            !MailAddress.TryCreate(email, out var address) || address.Address != email ||
            !address.Host.Contains('.') || address.Host.EndsWith('.'))
            throw new AuthException(400, "Укажите корректный адрес электронной почты.");
        return email.ToLowerInvariant();
    }

    public static string Password(string? value, bool registration)
    {
        if (value is null || value.Length < (registration ? 8 : 1) || value.Length > 128 ||
            (registration && string.IsNullOrWhiteSpace(value)))
            throw new AuthException(400, registration ? "Пароль должен содержать от 8 до 128 символов." : "Укажите пароль длиной до 128 символов.");
        return value;
    }

    public static string ZodiacSign(string? value)
    {
        var sign = value?.Trim().ToLowerInvariant() ?? string.Empty;
        string[] allowed = ["", "aries", "taurus", "gemini", "cancer", "leo", "virgo", "libra", "scorpio", "sagittarius", "capricorn", "aquarius", "pisces"];
        if (!allowed.Contains(sign))
            throw new AuthException(400, "Укажите знак зодиака на английском, например aries, или оставьте поле пустым.");
        return sign;
    }

    [GeneratedRegex("^[A-Za-z0-9_]{3,32}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex UsernamePattern();
}
