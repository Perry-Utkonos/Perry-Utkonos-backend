using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Recommendations.Application;

namespace Recommendations.Infrastructure;

public sealed class RecommendationsDb(DbContextOptions<RecommendationsDb> options)
    : DbContext(options), IRecommendationStore
{
    public async Task<IReadOnlyList<StoredRecommendation>> GetAsync(Guid userId, DateOnly date, CancellationToken ct) =>
        await Database.SqlQuery<StoredRecommendation>($"""
            SELECT "Id", "UserId", "TargetUserId", "PeerName", "PeerSign", "Date", "Score", "Reason", "CreatedAt"
            FROM recommendations."DailyRecommendations"
            WHERE "UserId" = {userId} AND "Date" = {date}
            ORDER BY "Score" DESC, "TargetUserId"
            """).ToListAsync(ct);

    public async Task ReplaceAsync(Guid userId, DateOnly date, IReadOnlyList<StoredRecommendation> items, CancellationToken ct)
    {
        await using var tx = await Database.BeginTransactionAsync(ct);
        var targets = items.Select(i => i.TargetUserId).ToArray();
        await Database.ExecuteSqlAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({userId}::text, 0));
            DELETE FROM recommendations."DailyRecommendations"
            WHERE "UserId"={userId} AND "Date"={date} AND NOT ("TargetUserId" = ANY({targets}))
            """, ct);
        foreach (var item in items)
        {
            await Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO recommendations."DailyRecommendations"
                    ("Id", "UserId", "TargetUserId", "PeerName", "PeerSign", "Date", "Score", "Reason", "CreatedAt")
                VALUES
                    ({item.Id}, {item.UserId}, {item.TargetUserId}, {item.PeerName}, {item.PeerSign},
                     {item.Date}, {item.Score}, {item.Reason}, {item.CreatedAt})
                ON CONFLICT ("UserId", "TargetUserId", "Date") DO UPDATE
                SET "PeerName" = EXCLUDED."PeerName",
                    "PeerSign" = EXCLUDED."PeerSign",
                    "Score" = EXCLUDED."Score",
                    "Reason" = EXCLUDED."Reason"
                """, ct);
        }
        await tx.CommitAsync(ct);
    }
}

public static class RecommendationsServiceCollectionExtensions
{
    public static IServiceCollection AddRecommendations(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        services.AddDbContext<RecommendationsDb>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IRecommendationStore>(sp => sp.GetRequiredService<RecommendationsDb>());
        return services;
    }

    public static async Task InitializeSchema(this RecommendationsDb db, CancellationToken ct = default)
    {
        await using var stream = typeof(RecommendationsDb).Assembly.GetManifestResourceStream("Recommendations.Initial.sql")
            ?? throw new InvalidOperationException("Не найден скрипт схемы Recommendations.");
        using var reader = new StreamReader(stream);
        await db.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync(ct), ct);
    }
}
