using MediatR;
using Npgsql;
using Scrapper.Contracts;

namespace Perry.Api.BackgroundServices;

public sealed class ScheduleWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<ScheduleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Schedule (Horoscope) starting...");
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));

        try
        {
            await RunOnceAsync(stoppingToken);
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        logger.LogInformation("Schedule (Horoscope) stopped.");
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var date = HoroscopeDay.Today;
            // Keep the session lock on a dedicated physical connection. Disposal also releases it on error.
            var settings = new NpgsqlConnectionStringBuilder(config.GetConnectionString("Scrapper"))
                { Pooling = false, Multiplexing = false };
            await using var db = new NpgsqlConnection(settings.ConnectionString);
            await db.OpenAsync(stoppingToken);
            await using var claim = new NpgsqlCommand("SELECT pg_try_advisory_lock(1346720338, 1)", db);
            if (await claim.ExecuteScalarAsync(stoppingToken) is not true) return;
            await using var done = new NpgsqlCommand("""
                SELECT EXISTS(SELECT FROM horoscope."DailyRuns" WHERE "Date"=$1)
                """, db);
            done.Parameters.AddWithValue(date);
            if (await done.ExecuteScalarAsync(stoppingToken) is true) return;

            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var results = await mediator.Send(new UpdateDailyHoroscopesCommand(date), stoppingToken);
            if (results.Length == ZodiacSigns.All.Count && results.All(r => r.Success) && date == HoroscopeDay.Today)
            {
                await using var complete = new NpgsqlCommand("""
                    INSERT INTO horoscope."DailyRuns" ("Date") VALUES ($1) ON CONFLICT DO NOTHING
                    """, db);
                complete.Parameters.AddWithValue(date);
                await complete.ExecuteNonQueryAsync(stoppingToken);
            }
            logger.LogInformation("=== Гороскопы обновлены: {Success}/{Total} ===",
                results.Count(r => r.Success), results.Length);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка в ежедневном джобе гороскопов");
        }
    }
}
