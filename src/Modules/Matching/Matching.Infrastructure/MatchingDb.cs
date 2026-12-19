using Matching.Application;
using Matching.Contracts;
using Matching.Domain;
using Microsoft.EntityFrameworkCore;

namespace Matching.Infrastructure;

public sealed class MatchingDb(DbContextOptions<MatchingDb> options) : DbContext(options), IMatchingStore
{
    private static DateOnly AdultCutoff => DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-18);
    private DbSet<Pair> Pairs => Set<Pair>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Pair>().ToTable("Pairs", "matching").HasKey(p => new { p.A, p.B });
    }

    public Task<bool> IsBlocked(Guid actor, Guid peer, CancellationToken ct) =>
        Pairs.AnyAsync(p => ((p.A == actor && p.B == peer) || (p.A == peer && p.B == actor))
            && (p.BlockA || p.BlockB), ct);

    public async Task<LikesDto> Likes(Guid actor, CancellationToken ct)
    {
        var votes = await Pairs.AsNoTracking().Where(p => p.A == actor || p.B == actor)
            .Select(p => new { Peer = p.A == actor ? p.B : p.A, Mine = p.A == actor ? p.VoteA : p.VoteB,
                Name = p.A == actor ? p.SavedNameA : p.SavedNameB,
                Blocked = p.A == actor ? p.BlockA : p.BlockB, Theirs = p.A == actor ? p.VoteB : p.VoteA }).ToListAsync(ct);
        return new(votes.Where(p => p.Mine == 1).Select(p => p.Peer).ToArray(),
            votes.Where(p => p.Theirs == 1).Select(p => p.Peer).ToArray(),
            votes.Where(p => p.Blocked).Select(p => p.Peer).ToArray(),
            votes.Where(p => p.Mine == -1).Select(p => p.Peer).ToArray(),
            votes.Where(p => (p.Blocked || p.Mine == -1) && p.Name != null)
                .ToDictionary(p => p.Peer, p => p.Name!));
    }

    public Task<Guid[]> Feed(Guid actor, int limit, int offset, CancellationToken ct) =>
        Database.SqlQuery<Guid>($"""
            SELECT p."UserId" AS "Value" FROM profiles."Profiles" p
            LEFT JOIN matching."Pairs" m ON m."A" = LEAST({actor},p."UserId")
              AND m."B" = GREATEST({actor},p."UserId")
            WHERE p."Visible" AND p."OnboardingCompleted" AND p."BirthDate" <= {AdultCutoff}
              AND EXISTS (SELECT 1 FROM profiles."Profiles" me WHERE me."UserId" = {actor}
                  AND me."Visible" AND me."OnboardingCompleted" AND me."BirthDate" <= {AdultCutoff})
              AND p."UserId" <> {actor}
              AND (m."A" IS NULL OR (NOT m."BlockA" AND NOT m."BlockB"
              AND CASE WHEN m."A" = {actor} THEN m."VoteA" ELSE m."VoteB" END = 0))
            ORDER BY p."UpdatedAt" DESC, p."UserId" LIMIT {limit} OFFSET {offset}
            """).ToArrayAsync(ct);

    public Task<MatchDto[]> Matches(Guid actor, CancellationToken ct) =>
        Pairs.Where(p => p.MatchId != null && (p.A == actor || p.B == actor))
            .OrderByDescending(p => p.MatchedAt)
            .Select(p => new MatchDto(p.MatchId!.Value, p.A == actor ? p.B : p.A, p.MatchedAt!.Value, "Собеседник"))
            .ToArrayAsync(ct);

    public async Task<Pair> Change(Guid actor, Guid peer, bool voting, Action<Pair> change, CancellationToken ct)
    {
        var (a, b) = actor.CompareTo(peer) < 0 ? (actor, peer) : (peer, actor);
        await using var tx = await Database.BeginTransactionAsync(ct);
        var count = await Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM profiles."Profiles" WHERE "UserId" IN ({a}, {b})
              AND (NOT {voting} OR ("Visible" AND "OnboardingCompleted" AND "BirthDate" <= {AdultCutoff}))
            """).SingleAsync(ct);
        if (count != 2) throw new MatchingException(404, "Анкета не найдена.");

        // One canonical row per pair serializes reciprocal likes, even on first contact.
        await Database.ExecuteSqlAsync($"""
            INSERT INTO matching."Pairs" ("A","B") VALUES ({a},{b}) ON CONFLICT DO NOTHING
            """, ct);
        var pair = (await Pairs.FromSqlInterpolated($"""
            SELECT * FROM matching."Pairs" WHERE "A"={a} AND "B"={b} FOR UPDATE
            """).ToListAsync(ct)).Single();
        // Retain the label the actor could see, never fetch a new name after a block.
        var wasBlocked = pair.BlockA || pair.BlockB;
        var previousMatch = pair.MatchId;
        change(pair);
        if (!wasBlocked && (actor == a ? pair.BlockA || pair.VoteA == -1 : pair.BlockB || pair.VoteB == -1))
        {
            var name = await Database.SqlQuery<string>($"""
                SELECT "DisplayName" AS "Value" FROM profiles."Profiles" WHERE "UserId"={peer} AND "Visible"
                  AND "OnboardingCompleted" AND "BirthDate" <= {AdultCutoff}
                  AND EXISTS (SELECT 1 FROM profiles."Profiles" WHERE "UserId"={actor}
                    AND "OnboardingCompleted" AND "BirthDate" <= {AdultCutoff})
                """).SingleOrDefaultAsync(ct);
            if (actor == a) pair.SavedNameA = name;
            else pair.SavedNameB = name;
        }
        await SaveChangesAsync(ct);
        if (previousMatch is Guid ended && pair.MatchId is null)
            await Database.ExecuteSqlAsync($"""
                SELECT pg_notify('perry_events_v1', 'ended:' || {ended}::text || ':' || {a}::text || ':' || {b}::text)
                """, ct);
        await tx.CommitAsync(ct);
        return pair;
    }

    public Task<bool> IsActive(Guid matchId, CancellationToken ct) =>
        Pairs.AnyAsync(p => p.MatchId == matchId, ct);

    public async Task<Guid[]> ActiveMatchUserIds(CancellationToken ct)
    {
        var pairs = await Pairs.AsNoTracking()
            .Where(p => p.MatchId != null && !p.BlockA && !p.BlockB)
            .Select(p => new { p.A, p.B })
            .ToArrayAsync(ct);
        return pairs.SelectMany(p => new[] { p.A, p.B }).Distinct().ToArray();
    }

    public Task<MatchCreatedEvent[]> Pending(CancellationToken ct) =>
        Pairs.Where(p => p.Pending).OrderBy(p => p.MatchedAt).Take(50)
            .Select(p => new MatchCreatedEvent(p.MatchId!.Value, p.A, p.B)).ToArrayAsync(ct);

    public Task Complete(Guid matchId, CancellationToken ct) =>
        // Only the dispatcher that clears Pending broadcasts. A retry or a concurrent unmatch is a no-op.
        Database.ExecuteSqlAsync($"""
            WITH completed AS (
                UPDATE matching."Pairs" SET "Pending"=false WHERE "MatchId"={matchId} AND "Pending"
                RETURNING "MatchId", "A", "B"
            )
            SELECT pg_notify('perry_events_v1', 'match:' || "MatchId" || ':' || "A" || ':' || "B") FROM completed
            """, ct);
}
