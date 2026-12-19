using MediatR;
using Profiles.Contracts;

namespace Matching.Contracts;

public sealed record GetLikes(Guid Actor) : IRequest<LikesDto>;
public sealed record LikesDto(Guid[] LikedUserIds, Guid[] IncomingUserIds, Guid[] BlockedUserIds, Guid[] PassedUserIds, Dictionary<Guid, string> SavedNames);
public sealed record GetFeed(Guid Actor, int Limit = 20, int Offset = 0) : IRequest<ProfileCard[]>;
public sealed record GetMatches(Guid Actor) : IRequest<MatchDto[]>;
public sealed record GetActiveMatchUserIds : IRequest<Guid[]>;
public sealed record MatchDto(Guid MatchId, Guid PeerId, DateTime MatchedAt, string DisplayName);
public sealed record PairAction(Guid Actor, Guid PeerId, string Action) : IRequest<PairResult>;
public sealed record PairResult(Guid? MatchId);
public sealed record MatchCreatedEvent(Guid MatchId, Guid UserA, Guid UserB) : INotification;
public sealed record MatchEndedEvent(Guid MatchId, Guid UserA, Guid UserB) : INotification;
public sealed class MatchingException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
