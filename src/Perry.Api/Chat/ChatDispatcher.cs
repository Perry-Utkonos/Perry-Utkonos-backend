using System.Text.Json;
using Chat.Infrastructure;
using MediatR;
using Chat.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Perry.Api.Chat;

internal sealed class ChatDispatcher(IServiceScopeFactory scopes, ILogger<ChatDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var access = scope.ServiceProvider.GetRequiredService<global::Chat.Application.IChatPolicy>();
                var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
                var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
                await using var tx = await db.Database.BeginTransactionAsync(stoppingToken);
                IQueryable<global::Chat.Domain.OutboxEvent> pending;
                if (access is LocalChatPolicy)
                {
                    // A standalone demo must never claim another instance's real-user events.
                    var ids = LocalChatUsers.All.Select(u => u.Id).ToArray();
                    pending = db.Outbox.FromSqlInterpolated($"""
                        SELECT o.* FROM chat."Outbox" o JOIN chat."Conversations" c ON c."Id"=o."ConversationId"
                        WHERE o."ProcessedAt" IS NULL AND c."UserA"=ANY({ids}) AND c."UserB"=ANY({ids})
                        ORDER BY o."CreatedAt" LIMIT 20 FOR UPDATE OF o SKIP LOCKED
                        """);
                }
                else
                    pending = db.Outbox.FromSqlRaw("""
                        SELECT * FROM chat."Outbox" WHERE "ProcessedAt" IS NULL
                        ORDER BY "CreatedAt" LIMIT 20 FOR UPDATE SKIP LOCKED
                        """);
                var events = await pending.ToListAsync(stoppingToken);
                foreach (var e in events)
                {
                    var c = await db.Conversations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == e.ConversationId, stoppingToken);
                    MessageDto message;
                    try
                    {
                        if (c is null) throw new JsonException("Missing conversation");
                        message = JsonSerializer.Deserialize<MessageDto>(e.Payload, JsonSerializerOptions.Web)
                            ?? throw new JsonException("Missing outbox message");
                        if (message.Id == Guid.Empty || message.ConversationId != c.Id ||
                            message.SenderId != c.UserA && message.SenderId != c.UserB ||
                            string.IsNullOrWhiteSpace(message.Body) || message.Sequence < 1)
                            throw new JsonException("Invalid outbox message");
                    }
                    catch (JsonException)
                    {
                        // Quarantine malformed payloads without changing existing databases.
                        // PostgreSQL maps DateTime.MinValue to -infinity. Reset to NULL after repair.
                        logger.LogError("Invalid chat outbox event {EventId}; quarantined", e.Id);
                        e.ProcessedAt = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
                        continue;
                    }
                    var recipient = message.SenderId == c.UserA ? c.UserB : c.UserA;
                    if (await access.CanSend(message.SenderId, recipient, stoppingToken))
                        await publisher.Publish(new MessageSentEvent(e.Id, recipient, message), stoppingToken);
                    e.ProcessedAt = DateTime.UtcNow;
                }
                await db.SaveChangesAsync(stoppingToken);
                await tx.CommitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Chat outbox dispatch failed"); }
            try { await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
