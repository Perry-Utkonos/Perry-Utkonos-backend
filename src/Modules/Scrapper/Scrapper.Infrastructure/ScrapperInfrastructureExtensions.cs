using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scrapper.Application;

namespace Scrapper.Infrastructure;

public static class ScrapperInfrastructureExtensions
{
    public static IServiceCollection AddScrapper(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        services.AddDbContext<HoroscopeDb>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IHoroscopeStore>(sp => sp.GetRequiredService<HoroscopeDb>());
        services.AddSingleton(_ =>
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PerryHoroscopeBot/1.0");
            return client;
        });
        services.AddScoped<IHoroscopeParser, HoroscopeParser>();
        return services;
    }

    public static async Task InitializeSchema(this HoroscopeDb db, CancellationToken ct = default)
    {
        await using var stream = typeof(HoroscopeDb).Assembly.GetManifestResourceStream("Scrapper.Initial.sql")
            ?? throw new InvalidOperationException("Не найден скрипт схемы Scrapper.");
        using var reader = new StreamReader(stream);
        await db.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync(ct), ct);
    }
}
