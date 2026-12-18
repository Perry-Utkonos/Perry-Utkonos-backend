namespace Recommendations.Application;

public sealed record StoredRecommendation(
    Guid Id,
    Guid UserId,
    Guid TargetUserId,
    string PeerName,
    string PeerSign,
    DateOnly Date,
    int Score,
    string Reason,
    DateTime CreatedAt);

public interface IRecommendationStore
{
    Task<IReadOnlyList<StoredRecommendation>> GetAsync(Guid userId, DateOnly date, CancellationToken ct);
    Task UpsertAsync(IReadOnlyList<StoredRecommendation> items, CancellationToken ct);
}
