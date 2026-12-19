using MediatR;
using Microsoft.Extensions.Logging;
using Scrapper.Contracts;
using Scrapper.Domain;

namespace Scrapper.Application;

public sealed class UpdateDailyHoroscopesHandler(IHoroscopeParser parser, IHoroscopeStore store,
    ILogger<UpdateDailyHoroscopesHandler> logger, IPublisher publisher)
    : IRequestHandler<UpdateDailyHoroscopesCommand, HoroscopeResult[]>
{
    public async Task<HoroscopeResult[]> Handle(UpdateDailyHoroscopesCommand request, CancellationToken cancellationToken)
    {
        var date = request.Date ?? HoroscopeDay.Today;
        if (date != HoroscopeDay.Today) return [];
        var results = new List<HoroscopeResult>(ZodiacSigns.All.Count);

        for (var i = 0; i < ZodiacSigns.All.Count; i++)
        {
            var sign = ZodiacSigns.All[i];
            try
            {
                if (date != HoroscopeDay.Today) return results.ToArray();
                if (await store.GetAsync(sign, date, cancellationToken) is { } cached)
                {
                    results.Add(new HoroscopeResult(sign, cached.Text, true));
                    continue;
                }
                logger.LogInformation("Скраппим гороскоп для: {Sign}", sign);
                var text = await parser.FetchHoroscopeAsync(sign, cancellationToken);
                if (date != HoroscopeDay.Today) return results.ToArray();
                await store.UpsertAsync(new DailyHoroscope
                {
                    ZodiacSign = sign,
                    Date = date,
                    Text = text,
                    UpdatedAt = DateTime.UtcNow
                }, cancellationToken);
                results.Add(new HoroscopeResult(sign, text, true));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ошибка при скраппинге {Sign}", sign);
                results.Add(new HoroscopeResult(sign, string.Empty, false, ex.Message));
            }

            if (i < ZodiacSigns.All.Count - 1)
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }

        logger.LogInformation("Гороскопы обновлены: {Success}/{Total}",
            results.Count(r => r.Success), results.Count);
        if (results.All(r => r.Success) && date == HoroscopeDay.Today)
            await publisher.Publish(new DailyHoroscopesUpdatedEvent(date), cancellationToken);
        return results.ToArray();
    }
}

public sealed class GetHoroscopeHandler(IHoroscopeParser parser, ILogger<GetHoroscopeHandler> logger)
    : IRequestHandler<GetHoroscopeCommand, HoroscopeResult>
{
    public async Task<HoroscopeResult> Handle(GetHoroscopeCommand request, CancellationToken cancellationToken)
    {
        var sign = ZodiacSigns.Normalize(request.ZodiacSign);
        if (sign is null)
            return new HoroscopeResult(request.ZodiacSign ?? string.Empty, string.Empty, false, "Неизвестный знак зодиака.");

        try
        {
            var text = await parser.FetchHoroscopeAsync(sign, cancellationToken);
            return new HoroscopeResult(sign, text, true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при скраппинге {Sign}", sign);
            return new HoroscopeResult(sign, string.Empty, false, ex.Message);
        }
    }
}

public sealed class GetDailyHoroscopeHandler(IHoroscopeParser parser, IHoroscopeStore store,
    ILogger<GetDailyHoroscopeHandler> logger)
    : IRequestHandler<GetDailyHoroscopeQuery, DailyHoroscopeDto?>
{
    public async Task<DailyHoroscopeDto?> Handle(GetDailyHoroscopeQuery request, CancellationToken cancellationToken)
    {
        var sign = ZodiacSigns.Normalize(request.ZodiacSign);
        if (sign is null) return null;

        var date = request.Date ?? HoroscopeDay.Today;
        var stored = await store.GetAsync(sign, date, cancellationToken);
        if (stored is null)
        {
            if (date != HoroscopeDay.Today) return null;
            try
            {
                var text = await parser.FetchHoroscopeAsync(sign, cancellationToken);
                if (date != HoroscopeDay.Today) return null;
                stored = new DailyHoroscope
                {
                    ZodiacSign = sign,
                    Date = date,
                    Text = text,
                    UpdatedAt = DateTime.UtcNow
                };
                await store.UpsertAsync(stored, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Не удалось получить гороскоп на {Date} для {Sign}", date, sign);
                return null;
            }
        }

        return new DailyHoroscopeDto(stored.ZodiacSign, stored.Date, stored.Text, stored.UpdatedAt);
    }
}
