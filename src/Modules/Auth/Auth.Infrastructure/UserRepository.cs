using Auth.Application;
using Auth.Domain;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure;

internal sealed class UserRepository(AuthDbContext db) : IUserRepository
{
    public Task<User?> FindByUsername(string normalizedUsername, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.NormalizedUsername == normalizedUsername, ct);

    public Task<User?> FindByEmail(string email, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Email == email, ct);

    public Task<User?> FindById(Guid id, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);

    // A duplicate username or email is an expected conflict, not a failed EF save operation.
    public async Task<bool> TryCreate(User user, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO identity."Users" ("Id", "Username", "NormalizedUsername", "Email", "PasswordHash", "ZodiacSign",
                "BirthDate", "BirthTime", "BirthCity", "BirthLatitude", "BirthLongitude", "BirthUtcOffsetMinutes", "NatalChart", "CreatedAt")
            VALUES ({user.Id}, {user.Username}, {user.NormalizedUsername}, {user.Email}, {user.PasswordHash}, {user.ZodiacSign},
                    {user.BirthDate}, {user.BirthTime}, {user.BirthCity}, {user.BirthLatitude}, {user.BirthLongitude},
                    {user.BirthUtcOffsetMinutes}, {user.NatalChart}, {user.CreatedAt})
            ON CONFLICT DO NOTHING
            """, ct) == 1;

    public async Task<IReadOnlyList<User>> List(int limit, CancellationToken ct) =>
        await db.Users.AsNoTracking().OrderBy(x => x.NormalizedUsername).Take(Math.Clamp(limit, 1, 100)).ToListAsync(ct);
}
