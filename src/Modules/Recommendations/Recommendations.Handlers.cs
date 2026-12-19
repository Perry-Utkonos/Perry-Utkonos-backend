using System.Globalization;
using Compatibility.Contracts;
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
        ProfileCompatibilityData? myProfile = null;
        try
        {
            myProfile = await sender.Send(new GetProfileBirthData(userId, userId), ct);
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

        var mySign = RecommendationCalculator.NormalizeSign(myProfile?.Sign);
        var myTags = TagsOf(myProfile);
        var horoscopes = new Dictionary<string, DailyHoroscopeDto?>(StringComparer.Ordinal);

        async Task<DailyHoroscopeDto?> HoroscopeAsync(string? sign)
        {
            if (sign is null) return null;
            if (horoscopes.TryGetValue(sign, out var cached)) return cached;
            DailyHoroscopeDto? loaded = null;
            try { loaded = await sender.Send(new GetDailyHoroscopeQuery(sign, date), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { logger.LogDebug(ex, "Horoscope unavailable for {Sign}", sign); }
            horoscopes[sign] = loaded;
            return loaded;
        }

        var myHoroscope = await HoroscopeAsync(mySign);
        var items = new List<StoredRecommendation>(matches.Length);

        foreach (var match in matches)
        {
            ProfileCompatibilityData peer;
            try
            {
                peer = await sender.Send(new GetProfileBirthData(userId, match.PeerId), ct);
            }
            catch (ProfileException)
            {
                continue;
            }

            var peerSign = RecommendationCalculator.NormalizeSign(peer.Sign);
            var peerTags = TagsOf(peer);
            var signScore = RecommendationCalculator.SignScore(mySign, peerSign);
            var interestScore = RecommendationCalculator.InterestScore(myTags, peerTags, out var common);

            var peerText = myHoroscope?.Text is null && peerSign is not null
                ? (await HoroscopeAsync(peerSign))?.Text
                : null;
            var baseReason = RecommendationCalculator.BuildReason(mySign, peerSign, common,
                myHoroscope?.Text, peerText);

            int? compatibilityScore = null;
            string? compatibilityText = null;
            if (myProfile?.BirthDate is { } myBirth && peer.BirthDate is { } peerBirth)
            {
                try
                {
                    var report = await sender.Send(new CalculateCompatibility(
                        new CompatibilityPersonInput(myBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                            Name: myProfile.DisplayName),
                        new CompatibilityPersonInput(peerBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                            Name: peer.DisplayName)), ct);
                    compatibilityScore = report.Result.Overall;
                    var highlight = report.Result.Highlights.FirstOrDefault()?.Text;
                    compatibilityText = $"Совместимость пары: {report.Result.Overall}% ({report.Result.Band})." +
                        (string.IsNullOrWhiteSpace(highlight) ? "" : " " + highlight);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogDebug(ex, "Compatibility unavailable for {UserId}-{PeerId}", userId, match.PeerId);
                }
            }

            // Compatibility adds the birth-date analysis (9 modules); interests stay part of the score.
            var score = compatibilityScore is { } compatibility
                ? Math.Clamp((int)Math.Round(0.70 * compatibility + 0.30 * interestScore, MidpointRounding.AwayFromZero), 0, 100)
                : RecommendationCalculator.TotalScore(signScore, interestScore);
            var reason = compatibilityText is null ? baseReason : $"{compatibilityText} {baseReason}";
            if (reason.Length > 900) reason = reason[..899] + "…";

            var peerName = !string.IsNullOrWhiteSpace(peer.DisplayName)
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

    private static HashSet<string> TagsOf(ProfileCompatibilityData? profile) =>
        RecommendationCalculator.NormalizeTags(profile is null
            ? Enumerable.Empty<string>()
            : profile.Interests.Concat(profile.Goals));

    private static RecommendationsDto[] Map(IReadOnlyList<StoredRecommendation> items) =>
        items.Select(r => new RecommendationsDto(
                r.Id, r.TargetUserId, r.Score, r.Reason, r.Date, r.CreatedAt,
                string.IsNullOrWhiteSpace(r.PeerName) ? null : r.PeerName,
                string.IsNullOrWhiteSpace(r.PeerSign) ? null : r.PeerSign))
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.TargetUserId)
            .ToArray();
}
