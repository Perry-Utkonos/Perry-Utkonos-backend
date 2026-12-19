using System.Globalization;
using System.Text.Json;
using Perry.Api.Gateway;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Auth.Application;
using Auth.Contracts;
using Auth.Infrastructure;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;

namespace Perry.Api.Auth;

public static class AuthModuleExtensions
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (configuration.GetValue<bool>("Auth:Local:Enabled") && !environment.IsDevelopment())
            throw new InvalidOperationException("Локальная инициализация Auth разрешена только в Development.");
        var connection = configuration.GetConnectionString("Auth")
            ?? throw new InvalidOperationException("Задайте ConnectionStrings:Auth для включения авторизации.");
        var jwt = new AuthJwtSettings(configuration, environment);
        services.AddAuthInfrastructure(connection, jwt);
        if (configuration.GetValue<bool>("Social:Enabled"))
            services.AddHostedService<RegistrationDispatcher>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = jwt.ValidationParameters;
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = WsGateway.ReadAccessToken,
                OnTokenValidated = async context =>
                {
                    if (!Guid.TryParse(context.Principal?.FindFirstValue("sub"), out var id) || id == Guid.Empty)
                    {
                        context.Fail("Missing user ID.");
                        return;
                    }
                    var sid = context.Principal!.FindFirstValue("sid");
                    if (sid is null && environment.IsDevelopment() && configuration.GetValue<bool>("Chat:Local:Enabled")
                        && configuration.GetValue<bool>("Chat:Local:DemoUsers") && Perry.Api.Chat.LocalChatUsers.Contains(id)) return;
                    if (!Guid.TryParse(sid, out var sessionId) ||
                        !await context.HttpContext.RequestServices.GetRequiredService<IAuthSessions>()
                            .IsActive(sessionId, id, context.HttpContext.RequestAborted))
                        context.Fail("Invalid session.");
                }
            };
        });
        services.AddAuthorization();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("auth-credentials", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retry.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };
        });
        return services;
    }

    public static void MapAuthModule(this WebApplication app)
    {
        MapRoutes(app.MapGroup("/auth").WithTags("Auth"));
        MapRoutes(app.MapGroup("/api/auth").ExcludeFromDescription());
    }

    private static void MapRoutes(RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try { return await next(context); }
            catch (AuthException ex) { return Results.Problem(statusCode: ex.Status, detail: ex.Message); }
        });
        group.MapPost("/register", async (RegisterCommand request, ISender sender, CancellationToken ct) =>
            Results.Created("/auth/me", await sender.Send(request, ct)))
            .AllowAnonymous().RequireRateLimiting("auth-credentials")
            .Produces<AuthResult>(201).ProducesProblem(400).ProducesProblem(409).Produces(429);
        group.MapPost("/login", async (LoginCommand request, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(request, ct)))
            .AllowAnonymous().RequireRateLimiting("auth-credentials")
            .Produces<AuthResult>().ProducesProblem(400).ProducesProblem(401).Produces(429);
        group.MapPost("/refresh", async (RefreshCommand request, ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(request, ct)))
            .AllowAnonymous().RequireRateLimiting("auth-credentials")
            .Produces<AuthResult>().ProducesProblem(401).Produces(429);
        group.MapPost("/logout", async (LogoutCommand request, ISender sender, CancellationToken ct) =>
        {
            await sender.Send(request, ct);
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting("auth-credentials");
        group.MapGet("/me", async (ClaimsPrincipal principal, IUserRepository users, CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var id))
                return Results.Unauthorized();
            var user = await users.FindById(id, ct);
            return user is null ? Results.Unauthorized()
                : Results.Ok(new AuthUser(user.Id, user.Username, user.ZodiacSign, ParseNatalChart(user.NatalChart), user.Email));
        }).RequireAuthorization().Produces<AuthUser>().Produces(401);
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
}
