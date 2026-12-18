using Scrapper.Domain;

namespace Scrapper.Application;

public interface IHoroscopeParser
{
    Task<string> FetchHoroscopeAsync(string zodiacSign, CancellationToken ct = default);
}

public interface IHoroscopeStore
{
    Task UpsertAsync(DailyHoroscope horoscope, CancellationToken ct);
    Task<DailyHoroscope?> GetAsync(string zodiacSign, DateOnly date, CancellationToken ct);
}
