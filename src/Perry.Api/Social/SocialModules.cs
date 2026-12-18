using Chat.Application;
using Chat.Infrastructure;
using Matching.Application;
using Matching.Contracts;
using Matching.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Perry.Api.Gateway;
using Profiles.Application;
using Profiles.Contracts;
using Profiles.Infrastructure;

namespace Perry.Api.Social;

internal static class SocialModules
{
    public static void AddSocial(this IServiceCollection services, string connection)
    {
        services.AddDbContext<ProfileDb>(o => o.UseNpgsql(connection));
        services.AddDbContext<MatchingDb>(o => o.UseNpgsql(connection));
        services.AddScoped<IProfileStore>(s => s.GetRequiredService<ProfileDb>());
        services.AddScoped<IProfileDirectory>(s => s.GetRequiredService<ProfileDb>());
        services.AddScoped<IProfileAccess>(s => s.GetRequiredService<MatchingDb>());
        services.AddScoped<IMatchingStore>(s => s.GetRequiredService<MatchingDb>());
        services.AddScoped<IChatPolicy, MatchPolicy>();
        services.AddScoped<SocialActions>();
        services.AddHostedService<MatchDispatcher>();
    }

    public static async Task InitializeSocial(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        foreach (DbContext db in new DbContext[] { scope.ServiceProvider.GetRequiredService<ProfileDb>(),
            scope.ServiceProvider.GetRequiredService<MatchingDb>() })
        {
            var name = db.GetType().Namespace!.Split('.')[0];
            await using var stream = db.GetType().Assembly.GetManifestResourceStream(name + ".Initial.sql")!;
            using var reader = new StreamReader(stream);
            await db.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync());
        }
    }
}

internal sealed class MatchPolicy(IMatchingStore matches, ChatDbContext db) : IChatPolicy
{
    public async Task<Guid[]?> AllowedPeers(Guid actor, CancellationToken ct) =>
        (await matches.Matches(actor, ct)).Select(m => m.PeerId).ToArray();

    public Task<bool> CanRead(Guid actor, Guid peer, CancellationToken ct) => CanSend(actor, peer, ct);

    public Task<bool> CanCreate(Guid actor, Guid peer, CancellationToken ct) => CanSend(actor, peer, ct);

    public async Task<bool> CanSend(Guid actor, Guid peer, CancellationToken ct)
    {
        var (a,b) = actor.CompareTo(peer) < 0 ? (actor,peer) : (peer,actor);
        // Share the chat transaction so a block cannot commit halfway through an insert.
        return (await db.Database.SqlQuery<Guid>($"""
            SELECT "MatchId" AS "Value" FROM matching."Pairs"
            WHERE "A"={a} AND "B"={b} AND "MatchId" IS NOT NULL FOR SHARE
            """).ToListAsync(ct)).Count == 1;
    }
}

internal sealed record LikeResult(Guid TargetUserId, bool IsMatch, Guid? ConversationId, Guid? MatchId);

internal sealed class SocialActions(ISender sender, IChatService chat)
{
    public async Task<LikeResult> Apply(Guid actor, Guid peer, string action, CancellationToken ct)
    {
        var result = await sender.Send(new PairAction(actor, peer, action), ct);
        Guid? conversation = result.MatchId.HasValue
            ? (await chat.Create(actor, peer, ct)).Id : null;
        return new(peer, result.MatchId.HasValue, conversation, result.MatchId);
    }
}

// Pending is committed with the match. A restart retries creation using Chat's unique pair index.
internal sealed class MatchDispatcher(IServiceScopeFactory scopes, ILogger<MatchDispatcher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IMatchingStore>();
                var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
                foreach (var e in await store.Pending(ct))
                {
                    if (!await store.IsActive(e.MatchId, ct)) continue;
                    await publisher.Publish(e, ct);
                    await store.Complete(e.MatchId, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { log.LogError(ex, "Match dispatch failed"); }
        }
    }
}

internal sealed class MatchNotifications(INotifier notifier, IServiceProvider services) :
    INotificationHandler<MatchCreatedEvent>, INotificationHandler<MatchEndedEvent>
{
    public async Task Handle(MatchCreatedEvent e, CancellationToken ct)
    {
        var chat = services.GetRequiredService<IChatService>();
        var conversation = await chat.Create(e.UserA, e.UserB, ct);
        if (!await services.GetRequiredService<IMatchingStore>().IsActive(e.MatchId, ct)) return;
        notifier.Notify(e.UserA, "matching.created", new { e.MatchId, peerId = e.UserB, conversationId = conversation.Id });
        notifier.Notify(e.UserB, "matching.created", new { e.MatchId, peerId = e.UserA, conversationId = conversation.Id });
    }

    public Task Handle(MatchEndedEvent e, CancellationToken ct)
    {
        notifier.Notify(e.UserA, "matching.ended", new { e.MatchId, peerId = e.UserB });
        notifier.Notify(e.UserB, "matching.ended", new { e.MatchId, peerId = e.UserA });
        return Task.CompletedTask;
    }
}
