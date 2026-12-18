using Microsoft.EntityFrameworkCore;
using Profiles.Application;
using Profiles.Contracts;
using Profiles.Domain;

namespace Profiles.Infrastructure;

public sealed class ProfileDb(DbContextOptions<ProfileDb> options) : DbContext(options), IProfileStore
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Profile>().ToTable("Profiles", "profiles").HasKey(p => p.UserId);
    }

    public Task Ensure(Guid actor, CancellationToken ct) => Database.ExecuteSqlAsync($"""
        INSERT INTO profiles."Profiles" ("UserId","Username","DisplayName","Sign","BirthDate","BirthTime","BirthCity")
        SELECT "Id","Username","Username",NULLIF("ZodiacSign",''),"BirthDate","BirthTime","BirthCity" FROM identity."Users" WHERE "Id" = {actor}
        ON CONFLICT ("UserId") DO NOTHING
        """, ct);

    public Task<Profile?> Find(Guid id, CancellationToken ct) =>
        Set<Profile>().SingleOrDefaultAsync(p => p.UserId == id, ct);

    public async Task<ProfileCard[]> Cards(Guid[] ids, CancellationToken ct) =>
        (await Set<Profile>().AsNoTracking().Where(p => ids.Contains(p.UserId) && p.Visible)
            .ToListAsync(ct)).Select(ProfileHandlers.Card).ToArray();

    public Task Save(CancellationToken ct) => SaveChangesAsync(ct);
}
