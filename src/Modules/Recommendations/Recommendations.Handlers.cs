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
    public Task<RecommendationsDto[]> Handle(GetRecommendations request, CancellationToken ct) =>
        Load(request.Actor, request.Date ?? HoroscopeDay.Today, false, ct);

    public Task<RecommendationsDto[]> Handle(RebuildMyRecommendations request, CancellationToken ct) =>
        Load(request.Actor, request.Date ?? HoroscopeDay.Today, true, ct);

    private async Task<RecommendationsDto[]> Load(Guid actor, DateOnly date, bool rebuild, CancellationToken ct)
    {
        if (date == HoroscopeDay.Today)
        {
            var stored = await store.GetAsync(actor, date, ct);
            var active = await sender.Send(new GetMatches(actor), ct);
            if (rebuild || !active.Select(m => m.PeerId).ToHashSet().SetEquals(stored.Select(r => r.TargetUserId)))
                await GenerateForUserAsync(actor, date, ct);
        }

        // Recheck the live match and visibility even for historical results and after a slow rebuild.
        var rows = await store.GetAsync(actor, date, ct);
        var allowed = (await sender.Send(new GetMatches(actor), ct)).Select(m => m.PeerId).ToHashSet();
        var visible = new List<StoredRecommendation>();
        foreach (var row in rows.Where(row => allowed.Contains(row.TargetUserId)))
        {
            try { await sender.Send(new GetProfile(actor, row.TargetUserId), ct); }
            catch (ProfileException) { continue; }
            visible.Add(row);
        }
        return Map(visible);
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
        if (matches.Length == 0)
        {
            await store.ReplaceAsync(userId, date, [], ct);
            return;
        }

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
                continue;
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

        await store.ReplaceAsync(userId, date, items, ct);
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
