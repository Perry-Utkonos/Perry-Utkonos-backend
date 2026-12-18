using MediatR;

namespace Recommendations.Contracts;

public sealed record RecommendationsDto(
    Guid Id,
    Guid TargetUserId,
    int Score,
    string Reason,
    DateOnly Date,
    DateTime CreatedAt,
    string? PeerName,
    string? PeerSign);

public sealed record GetRecommendations(Guid Actor, DateOnly? Date = null) : IRequest<RecommendationsDto[]>;

public sealed record RebuildMyRecommendations(Guid Actor, DateOnly? Date = null) : IRequest<RecommendationsDto[]>;
