using System.Security.Cryptography;
using Auth.Application;
using Auth.Domain;
using Auth.Infrastructure;
using Perry.Api.Chat;

namespace Perry.Api.Auth;

internal static class LocalAuthSetup
{
    public static async Task InitializeLocalAuth(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
            throw new InvalidOperationException("Локальная инициализация Auth разрешена только в Development.");
        await using var scope = app.Services.CreateAsyncScope();
        var ct = app.Lifetime.ApplicationStopping;
        await AuthInfrastructureExtensions.InitializeLocalSchema(scope.ServiceProvider.GetRequiredService<AuthDbContext>(), ct);
        if (!app.Configuration.GetValue<bool>("Chat:Local:Enabled") ||
            !app.Configuration.GetValue<bool>("Chat:Local:DemoUsers")) return;
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        foreach (var demo in LocalChatUsers.All)
        {
            var normalized = demo.Alias.ToUpperInvariant();
            var existing = await users.FindByUsername(normalized, ct);
            if (existing is not null)
            {
                if (existing.Id != demo.Id)
                    throw new InvalidOperationException($"Демонстрационное имя {demo.Alias} уже занято другим пользователем.");
                continue;
            }
            var user = new User
            {
                Id = demo.Id, Username = demo.Alias, NormalizedUsername = normalized,
                BirthDate = new DateOnly(2000, 1, 1), ZodiacSign = "capricorn"
            };
            user.PasswordHash = passwords.Hash(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            if (!await users.TryCreate(user, ct))
            {
                var concurrent = await users.FindByUsername(normalized, ct);
                if (concurrent?.Id != demo.Id)
                    throw new InvalidOperationException($"Не удалось инициализировать пользователя {demo.Alias}.");
            }
        }
    }
}
