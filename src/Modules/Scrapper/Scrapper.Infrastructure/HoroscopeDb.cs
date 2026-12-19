using Microsoft.EntityFrameworkCore;
using Scrapper.Application;
using Scrapper.Domain;

namespace Scrapper.Infrastructure;

public sealed class HoroscopeDb(DbContextOptions<HoroscopeDb> options) : DbContext(options), IHoroscopeStore
{
    public DbSet<DailyHoroscope> DailyHoroscopes => Set<DailyHoroscope>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<DailyHoroscope>();
        entity.ToTable("DailyHoroscopes", "horoscope");
        entity.HasKey(x => new { x.ZodiacSign, x.Date });
        entity.Property(x => x.ZodiacSign).HasMaxLength(16).IsRequired();
        entity.Property(x => x.Text).IsRequired();
    }

    public Task UpsertAsync(DailyHoroscope horoscope, CancellationToken ct) =>
        Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO horoscope."DailyHoroscopes" ("ZodiacSign", "Date", "Text", "UpdatedAt")
            VALUES ({horoscope.ZodiacSign}, {horoscope.Date}, {horoscope.Text}, {horoscope.UpdatedAt})
            ON CONFLICT ("ZodiacSign", "Date") DO UPDATE
            SET "Text" = EXCLUDED."Text", "UpdatedAt" = EXCLUDED."UpdatedAt"
            """, ct);

    public Task<DailyHoroscope?> GetAsync(string zodiacSign, DateOnly date, CancellationToken ct) =>
        DailyHoroscopes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.ZodiacSign == zodiacSign && x.Date == date, ct);
}
