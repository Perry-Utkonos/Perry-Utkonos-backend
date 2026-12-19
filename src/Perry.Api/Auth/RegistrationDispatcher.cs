using Auth.Contracts;
using Auth.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Perry.Api.Auth;

internal sealed class RegistrationDispatcher(IServiceScopeFactory scopes, ILogger<RegistrationDispatcher> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
                var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
                await using var tx = await db.Database.BeginTransactionAsync(stoppingToken);
                var pending = await db.Database.SqlQuery<UserRegisteredEvent>($"""
                    SELECT u."Id" AS "UserId", u."BirthDate", u."BirthTime", u."BirthCity"
                    FROM identity."RegistrationOutbox" o JOIN identity."Users" u ON u."Id" = o."UserId"
                    ORDER BY o."CreatedAt" LIMIT 20 FOR UPDATE OF o SKIP LOCKED
                    """).ToListAsync(stoppingToken);
                foreach (var registration in pending)
                {
                    await publisher.Publish(registration, stoppingToken);
                    await db.Database.ExecuteSqlAsync($"""
                        DELETE FROM identity."RegistrationOutbox" WHERE "UserId" = {registration.UserId}
                        """, stoppingToken);
                }
                await tx.CommitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { log.LogError(ex, "Registration dispatch failed"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
