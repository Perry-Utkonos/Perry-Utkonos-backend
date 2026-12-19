using Auth.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Auth.Infrastructure;

public static class AuthInfrastructureExtensions
{
    public static IServiceCollection AddAuthInfrastructure(this IServiceCollection services, string connectionString, AuthJwtSettings jwt)
    {
        services.AddDbContext<AuthDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddScoped<IAuthSessions, AuthSessions>();
        services.AddSingleton(jwt);
        services.AddSingleton<IAuthTokenIssuer, JwtTokenIssuer>();
        return services;
    }

    public static async Task InitializeLocalSchema(AuthDbContext db, CancellationToken ct)
    {
        await using var stream = typeof(AuthDbContext).Assembly.GetManifestResourceStream("Auth.InitialSchema.sql")
            ?? throw new InvalidOperationException("Не найден скрипт схемы Auth.");
        using var reader = new StreamReader(stream);
        var sql = await reader.ReadToEndAsync(ct);
        // EnsureCreated would skip auth when this shared database already contains chat tables.
        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }
}
