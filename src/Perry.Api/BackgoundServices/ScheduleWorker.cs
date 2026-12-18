using MediatR;
using Scrapper.Contracts;

namespace Perry.Api.BackgroundServices;

public sealed class ScheduleWorker(IServiceScopeFactory scopes, ILogger<ScheduleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Schedule (Horoscope) starting...");
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));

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
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var results = await mediator.Send(new UpdateDailyHoroscopesCommand(), stoppingToken);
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
