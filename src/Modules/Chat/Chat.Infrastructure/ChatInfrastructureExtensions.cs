using Chat.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chat.Infrastructure;

public static class ChatInfrastructureExtensions
{
    public static IServiceCollection AddChatInfrastructure(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        services.AddDbContext<ChatDbContext>(o => o.UseNpgsql(connectionString));
        services.AddScoped<IChatService, ChatService>();
        services.TryAddScoped<IChatPolicy, UnconfiguredChatPolicy>();
        return services;
    }

    public static async Task InitializeLocalSchema(this ChatDbContext db, CancellationToken ct = default)
    {
        await using var stream = typeof(ChatDbContext).Assembly.GetManifestResourceStream("Chat.Initial.sql")
            ?? throw new InvalidOperationException("Не найден скрипт схемы Chat.");
        using var reader = new StreamReader(stream);
        await db.Database.ExecuteSqlRawAsync(await reader.ReadToEndAsync(ct), ct);
    }
}

internal sealed class UnconfiguredChatPolicy : IChatPolicy
{
    public Task<bool> CanCreate(Guid actor, Guid peer, CancellationToken ct) =>
        throw new ChatException(503, "Монолит ещё не подключил правила доступа IChatPolicy");
    public Task<bool> CanSend(Guid actor, Guid peer, CancellationToken ct) =>
        throw new ChatException(503, "Монолит ещё не подключил правила доступа IChatPolicy");
}
