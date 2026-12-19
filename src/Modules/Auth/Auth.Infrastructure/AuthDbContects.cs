using Auth.Domain;
using Microsoft.EntityFrameworkCore;

namespace Auth.Infrastructure;

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();
        user.ToTable("Users", "identity");
        user.HasKey(x => x.Id);
        user.Property(x => x.Username).HasMaxLength(32).IsRequired();
        user.Property(x => x.NormalizedUsername).HasMaxLength(32).IsRequired();
        user.Property(x => x.Email).HasMaxLength(254);
        user.HasIndex(x => x.Email).IsUnique();
        user.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        user.Property(x => x.ZodiacSign).HasMaxLength(16).IsRequired();
        user.Property(x => x.BirthCity).HasMaxLength(120);
        user.HasIndex(x => x.NormalizedUsername).IsUnique();
    }
}
