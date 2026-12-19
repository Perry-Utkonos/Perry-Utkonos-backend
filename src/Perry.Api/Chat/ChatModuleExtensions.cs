using System.Security.Claims;
using MediatR;
using Perry.Api.Gateway;
using Chat.Application;
using Chat.Contracts;
using Chat.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Perry.Api.Chat;

public static class ChatModuleExtensions
{
    public static IServiceCollection AddChatModule(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connection = configuration.GetConnectionString("Chat")
            ?? throw new InvalidOperationException("Задайте ConnectionStrings:Chat для включения чата");
        services.AddChatInfrastructure(connection);
        var local = configuration.GetValue<bool>("Chat:Local:Enabled");
        if (local)
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Локальная авторизация разрешена только в Development");
            if (!configuration.GetValue<bool>("Auth:Enabled") && !configuration.GetValue<bool>("Social:Enabled"))
                services.AddScoped<IChatPolicy, LocalChatPolicy>();
            if (configuration.GetValue<bool>("Auth:Enabled"))
                services.AddSingleton<LocalChatTokens>();
            else
            {
                var tokens = new LocalChatTokens();
                services.AddSingleton(tokens);
                services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = tokens.ValidationParameters;
                    options.Events = new JwtBearerEvents { OnMessageReceived = WsGateway.ReadAccessToken };
                });
            }
        }
        else if (!configuration.GetValue<bool>("Auth:Enabled"))
        {
            var authority = configuration["Chat:Authentication:Authority"];
            var audience = configuration["Chat:Authentication:Audience"];
            if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri) || authorityUri.Scheme != "https" || string.IsNullOrWhiteSpace(audience))
                throw new InvalidOperationException("Задайте HTTPS Chat:Authentication:Authority и Chat:Authentication:Audience");
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.Audience = audience;
                options.Events = new JwtBearerEvents { OnMessageReceived = WsGateway.ReadAccessToken };
            });
        }
        services.AddAuthorization();
        // An instance without a policy must never claim another instance's outbox.
        if (configuration.GetValue<bool>("Social:Enabled") || local && !configuration.GetValue<bool>("Auth:Enabled"))
            services.AddHostedService<ChatDispatcher>();
        return services;
    }

    public static IEndpointRouteBuilder MapChatModule(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/chat").RequireAuthorization().WithTags("Chat");
        group.AddEndpointFilter(async (context, next) =>
        {
            try { return await next(context); }
            catch (ChatException ex) { return Results.Problem(statusCode: ex.Status, detail: ex.Message); }
        });
        group.MapPost("/conversations", async (CreateRequest r, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new CreateConversation(WsGateway.UserId(user), r.PeerId), ct)));
        group.MapGet("/conversations", async (ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new ListConversations(WsGateway.UserId(user)), ct)));
        group.MapGet("/conversations/{id:guid}/messages", async (Guid id, long? before, long? after, int? limit,
            ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetHistory(WsGateway.UserId(user), id, before, after, limit ?? 50), ct)));
        group.MapPost("/conversations/{id:guid}/messages", async (Guid id, SendRequest r, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new SendMessage(WsGateway.UserId(user), id, r), ct)));
        group.MapPut("/conversations/{id:guid}/read", async (Guid id, ReadRequest r, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(new MarkRead(WsGateway.UserId(user), id, r.Sequence), ct);
            return Results.NoContent();
        });
        group.MapGet("/conversations/{id:guid}/reads", async (Guid id, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetReads(WsGateway.UserId(user), id), ct)));
        return app;
    }
}
