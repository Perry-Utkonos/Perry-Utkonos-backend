using Matching.Contracts;
using MediatR;
using Microsoft.Extensions.Logging;
using Profiles.Contracts;
using Recommendations.Contracts;
using Scrapper.Contracts;

namespace Recommendations.Application;

public sealed class RecommendationsHandlers(IRecommendationStore store, ISender sender,
    ILogger<RecommendationsHandlers> logger)
    : IRequestHandler<GetRecommendations, RecommendationsDto[]>,
      IRequestHandler<RebuildMyRecommendations, RecommendationsDto[]>,
      INotificationHandler<DailyHoroscopesUpdatedEvent>
{
    public async Task<RecommendationsDto[]> Handle(GetRecommendations request, CancellationToken ct)
    {
        var date = request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var stored = await store.GetAsync(request.Actor, date, ct);
        if (stored.Count == 0)
        {
            await GenerateForUserAsync(request.Actor, date, ct);
            stored = await store.GetAsync(request.Actor, date, ct);
        }
        return Map(stored);
    }

    public async Task<RecommendationsDto[]> Handle(RebuildMyRecommendations request, CancellationToken ct)
    {
        var date = request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        await GenerateForUserAsync(request.Actor, date, ct);
        return Map(await store.GetAsync(request.Actor, date, ct));
    }

    public async Task Handle(DailyHoroscopesUpdatedEvent notification, CancellationToken ct)
    {
        var userIds = await sender.Send(new GetActiveMatchUserIds(), ct);
        foreach (var userId in userIds)
        {
            try
            {
                await GenerateForUserAsync(userId, notification.Date, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Recommendations generation failed for user {UserId}", userId);
            }
        }
    }

    private async Task GenerateForUserAsync(Guid userId, DateOnly date, CancellationToken ct)
    {
        ProfileCard? myCard = null;
        try
        {
            var mine = await sender.Send(new GetMyProfile(userId), ct);
            myCard = mine.Card;
        }
        catch (ProfileException ex)
        {
            logger.LogDebug(ex, "No own profile for user {UserId}", userId);
        }

        var matches = await sender.Send(new GetMatches(userId), ct);
        if (matches.Length == 0) return;

        var mySign = RecommendationCalculator.NormalizeSign(myCard?.Sign);
        var myTags = TagsOf(myCard);
        var horoscopes = new Dictionary<string, DailyHoroscopeDto?>(StringComparer.Ordinal);

        async Task<DailyHoroscopeDto?> HoroscopeAsync(string? sign)
        {
            if (sign is null) return null;
            if (horoscopes.TryGetValue(sign, out var cached)) return cached;
            var loaded = await sender.Send(new GetDailyHoroscopeQuery(sign, date), ct);
            horoscopes[sign] = loaded;
            return loaded;
        }

        var myHoroscope = await HoroscopeAsync(mySign);
        var items = new List<StoredRecommendation>(matches.Length);

        foreach (var match in matches)
        {
            ProfileCard? peer = null;
            try
            {
                peer = await sender.Send(new GetProfile(userId, match.PeerId), ct);
            }
            catch (ProfileException)
            {
                // A hidden peer profile does not invalidate the existing match.
            }

            var peerSign = RecommendationCalculator.NormalizeSign(peer?.Sign);
            var peerTags = TagsOf(peer);
            var signScore = RecommendationCalculator.SignScore(mySign, peerSign);
            var interestScore = RecommendationCalculator.InterestScore(myTags, peerTags, out var common);
            var score = RecommendationCalculator.TotalScore(signScore, interestScore);

            var peerText = myHoroscope?.Text is null && peerSign is not null
                ? (await HoroscopeAsync(peerSign))?.Text
                : null;
            var reason = RecommendationCalculator.BuildReason(mySign, peerSign, common,
                myHoroscope?.Text, peerText);

            var peerName = !string.IsNullOrWhiteSpace(peer?.DisplayName)
                ? peer.DisplayName
                : !string.IsNullOrWhiteSpace(match.DisplayName)
                    ? match.DisplayName
                    : "Собеседник";

            items.Add(new StoredRecommendation(
                Guid.NewGuid(), userId, match.PeerId, peerName, peerSign ?? string.Empty,
                date, score, reason, DateTime.UtcNow));
        }

        await store.UpsertAsync(items, ct);
    }

    private static HashSet<string> TagsOf(ProfileCard? card) =>
        RecommendationCalculator.NormalizeTags(card is null
            ? Enumerable.Empty<string>()
            : card.Interests.Concat(card.Goals));

    private static RecommendationsDto[] Map(IReadOnlyList<StoredRecommendation> items) =>
        items.Select(r => new RecommendationsDto(
                r.Id, r.TargetUserId, r.Score, r.Reason, r.Date, r.CreatedAt,
                string.IsNullOrWhiteSpace(r.PeerName) ? null : r.PeerName,
                string.IsNullOrWhiteSpace(r.PeerSign) ? null : r.PeerSign))
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.TargetUserId)
            .ToArray();
}
