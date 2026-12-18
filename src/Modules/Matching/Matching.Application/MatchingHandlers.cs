using Matching.Contracts;
using Matching.Domain;
using MediatR;
using Profiles.Contracts;

namespace Matching.Application;

public interface IMatchingStore : IProfileAccess
{
    Task<LikesDto> Likes(Guid actor, CancellationToken ct);
    Task<Guid[]> Feed(Guid actor, int limit, int offset, CancellationToken ct);
    Task<MatchDto[]> Matches(Guid actor, CancellationToken ct);
    Task<Pair> Change(Guid actor, Guid peer, bool voting, Action<Pair> change, CancellationToken ct);
    Task<bool> IsActive(Guid matchId, CancellationToken ct);
    Task<MatchCreatedEvent[]> Pending(CancellationToken ct);
    Task Complete(Guid matchId, CancellationToken ct);
    Task<Guid[]> ActiveMatchUserIds(CancellationToken ct);
}

public sealed class MatchingHandlers(IMatchingStore store, IProfileDirectory profiles, IPublisher events) :
    IRequestHandler<GetLikes, LikesDto>, IRequestHandler<GetFeed, ProfileCard[]>, IRequestHandler<GetMatches, MatchDto[]>,
    IRequestHandler<GetActiveMatchUserIds, Guid[]>, IRequestHandler<PairAction, PairResult>
{
    public Task<LikesDto> Handle(GetLikes query, CancellationToken ct) => store.Likes(query.Actor, ct);

    public Task<Guid[]> Handle(GetActiveMatchUserIds query, CancellationToken ct) => store.ActiveMatchUserIds(ct);

    public async Task<ProfileCard[]> Handle(GetFeed q, CancellationToken ct)
    {
        if (q.Offset < 0 || q.Limit is < 1 or > 100) throw new MatchingException(400, "Размер страницы от 1 до 100.");
        await profiles.Ensure(q.Actor, ct);
        var ids = await store.Feed(q.Actor, q.Limit, q.Offset, ct);
        var cards = await profiles.Cards(ids, ct);
        return cards.OrderBy(card => Array.IndexOf(ids, card.Id)).ToArray();
    }

    public async Task<MatchDto[]> Handle(GetMatches q, CancellationToken ct)
    {
        var matches = await store.Matches(q.Actor, ct);
        var names = (await profiles.Cards(matches.Select(m => m.PeerId).ToArray(), ct))
            .ToDictionary(p => p.Id, p => p.DisplayName);
        return matches.Select(m => names.TryGetValue(m.PeerId, out var name)
            ? m with { DisplayName = name } : m).ToArray();
    }

    public async Task<PairResult> Handle(PairAction command, CancellationToken ct)
    {
        var (actor, peer, action) = command;
        if (peer == Guid.Empty || actor == peer || action is not ("like" or "pass" or "unmatch" or "block" or "unblock"))
            throw new MatchingException(400, "Некорректный пользователь или действие.");
        await profiles.Ensure(actor, ct);
        Guid? ended = null;
        var pair = await store.Change(actor, peer, action is "like" or "pass", p =>
        {
            switch (action)
            {
                case "block":
                case "unblock":
                    if (action == "block") ended = p.MatchId;
                    p.Block(actor, action == "block");
                    break;
                case "unmatch":
                    if (!p.MatchId.HasValue) throw new MatchingException(404, "Мэтч не найден.");
                    ended = p.MatchId;
                    p.ClearMatch();
                    break;
                default:
                    if (p.BlockA || p.BlockB) throw new MatchingException(404, "Анкета недоступна.");
                    if (p.MatchId.HasValue && action == "pass")
                        throw new MatchingException(409, "Сначала отмените мэтч.");
                    p.Vote(actor, action == "like");
                    break;
            }
        }, ct);
        if (ended.HasValue) await events.Publish(new MatchEndedEvent(ended.Value, pair.A, pair.B), ct);
        return new PairResult(pair.MatchId);
    }
}
