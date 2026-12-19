using Microsoft.EntityFrameworkCore;
using Profiles.Application;
using Profiles.Contracts;
using Profiles.Domain;

namespace Profiles.Infrastructure;

public sealed class ProfileDb(DbContextOptions<ProfileDb> options) : DbContext(options), IProfileStore
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Profile>().Property(p => p.UpdatedAt).IsConcurrencyToken();
        model.Entity<Profile>().ToTable("Profiles", "profiles").HasKey(p => p.UserId);
    }

    public Task Ensure(Guid actor, CancellationToken ct) => Database.ExecuteSqlAsync($"""
        INSERT INTO profiles."Profiles" ("UserId","Username","DisplayName","Sign","BirthDate","BirthTime","BirthCity")
        SELECT "Id","Username",'',NULLIF("ZodiacSign",''),"BirthDate","BirthTime","BirthCity" FROM identity."Users" WHERE "Id" = {actor}
        ON CONFLICT ("UserId") DO NOTHING
        """, ct);

    public Task<Profile?> Find(Guid id, CancellationToken ct) =>
        Set<Profile>().SingleOrDefaultAsync(p => p.UserId == id, ct);

    public async Task<ProfileCard[]> Cards(Guid[] ids, CancellationToken ct) =>
        (await Set<Profile>().AsNoTracking().Where(p => ids.Contains(p.UserId) && p.Visible && p.OnboardingCompleted
                && p.BirthDate <= DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-18))
            .ToListAsync(ct)).Select(ProfileHandlers.Card).ToArray();

    public async Task Save(CancellationToken ct)
    {
        try { await SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ProfileException(409, "Анкета изменилась. Загрузите её заново и повторите сохранение.");
        }
    }
}
