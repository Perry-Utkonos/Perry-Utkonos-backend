using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Auth.Application;
using Auth.Contracts;
using Auth.Domain;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure;

// One session per sign-in. All rotated refresh tokens share the original expiry.
internal sealed class AuthSessions(AuthDbContext db, IUserRepository users, IAuthTokenIssuer issuer,
    IPublisher events) : IAuthSessions
{
    public async Task<AuthResult> Start(User user, bool register, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (register)
        {
            if (!await users.TryCreate(user, ct))
                throw new AuthException(409, "Логин или электронная почта уже заняты.");
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO identity."RegistrationOutbox" ("UserId") VALUES ({user.Id})
                """, ct);
        }

        var session = new Session(Guid.NewGuid(), user.Id, DateTimeOffset.UtcNow.AddDays(14));
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity."Sessions" ("Id", "UserId", "ExpiresAt")
            VALUES ({session.Id}, {user.Id}, {session.ExpiresAt})
            """, ct);
        var result = await Issue(user, session, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<bool> IsActive(Guid sessionId, Guid userId, CancellationToken ct) =>
        await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (SELECT 1 FROM identity."Sessions"
                WHERE "Id" = {sessionId} AND "UserId" = {userId}
                  AND NOT "Revoked" AND "ExpiresAt" > now()) AS "Value"
            """).SingleAsync(ct);

    public async Task<AuthResult> Refresh(string? token, CancellationToken ct)
    {
        var hash = Hash(token);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var session = await LockSession(hash, ct) ?? throw InvalidSession();
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE identity."RefreshTokens" SET "Used" = true WHERE "Hash" = {hash} AND NOT "Used"
            """, ct);
        if (changed != 1)
        {
            // Replay of an already rotated secret invalidates the entire session.
            await Revoke(session, ct);
            await tx.CommitAsync(ct);
            await events.Publish(new SessionRevokedEvent(session.Id), CancellationToken.None);
            throw InvalidSession();
        }
        var user = await users.FindById(session.UserId, ct) ?? throw InvalidSession();
        var result = await Issue(user, session, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task Logout(string? token, CancellationToken ct)
    {
        if (token?.Length != 64) return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var session = await LockSession(Hash(token), ct);
        if (session is null) return;
        await Revoke(session, ct);
        await tx.CommitAsync(ct);
        await events.Publish(new SessionRevokedEvent(session.Id), CancellationToken.None);
    }

    private sealed record Session(Guid Id, Guid UserId, DateTimeOffset ExpiresAt);

    private async Task<Session?> LockSession(string hash, CancellationToken ct) =>
        (await db.Database.SqlQuery<Session>($"""
            SELECT s."Id", s."UserId", s."ExpiresAt" FROM identity."Sessions" s
            JOIN identity."RefreshTokens" r ON r."SessionId" = s."Id"
            WHERE r."Hash" = {hash} AND NOT s."Revoked" AND s."ExpiresAt" > now()
            FOR UPDATE OF s
            """).ToListAsync(ct)).SingleOrDefault();

    private Task Revoke(Session session, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"""
            UPDATE identity."Sessions" SET "Revoked" = true WHERE "Id" = {session.Id};
            SELECT pg_notify('perry_events_v1', 'revoke:' || {session.Id}::text)
            """, ct);

    private async Task<AuthResult> Issue(User user, Session session, CancellationToken ct)
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO identity."RefreshTokens" ("Hash", "SessionId") VALUES ({Hash(secret)}, {session.Id})
            """, ct);
        var jwt = issuer.Issue(user.Id, user.Username, session.Id, session.ExpiresAt);
        return new AuthResult(jwt.AccessToken, jwt.ExpiresAt,
            new AuthUser(user.Id, user.Username, user.ZodiacSign, ParseNatalChart(user.NatalChart), user.Email),
            secret, session.ExpiresAt);
    }

    private static NatalChartDto? ParseNatalChart(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<NatalChartDto>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Hash(string? token) => token?.Length == 64
        ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)))
        : throw InvalidSession();

    private static AuthException InvalidSession() => new(401, "Сеанс истёк или отозван. Войдите заново.");
}
