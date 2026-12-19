using MediatR;

namespace Scrapper.Contracts;

public static class ZodiacSigns
{
    public static readonly IReadOnlyList<string> All =
    [
        "aries", "taurus", "gemini", "cancer", "leo", "virgo",
        "libra", "scorpio", "sagittarius", "capricorn", "aquarius", "pisces"
    ];

    public static string? Normalize(string? value)
    {
        var sign = value?.Trim().ToLowerInvariant();
        return sign is not null && All.Contains(sign) ? sign : null;
    }
}

public sealed record HoroscopeResult(string ZodiacSign, string HoroscopeText, bool Success, string? ErrorMessage = null);

public sealed record GetHoroscopeCommand(string ZodiacSign) : IRequest<HoroscopeResult>;

public sealed record UpdateDailyHoroscopesCommand(DateOnly? Date = null) : IRequest<HoroscopeResult[]>;

public sealed record GetDailyHoroscopeQuery(string ZodiacSign, DateOnly? Date = null) : IRequest<DailyHoroscopeDto?>;

public sealed record DailyHoroscopeDto(string ZodiacSign, DateOnly Date, string Text, DateTime UpdatedAt);

public sealed record DailyHoroscopesUpdatedEvent(DateOnly Date) : INotification;

public static class HoroscopeDay
{
    private static readonly TimeZoneInfo Moscow = TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow");
    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Moscow));
}
