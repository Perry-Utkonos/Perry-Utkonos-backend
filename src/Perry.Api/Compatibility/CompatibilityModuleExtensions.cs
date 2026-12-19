using System.Security.Claims;
using Compatibility.Contracts;
using MediatR;
using Perry.Api.Gateway;

namespace Perry.Api.Compatibility;

public static class CompatibilityModuleExtensions
{
    public static IServiceCollection AddCompatibility(this IServiceCollection services)
    {
        services.AddScoped<CompatibilityPeerCalculator>();
        return services;
    }

    public static IEndpointRouteBuilder MapCompatibilityModule(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/compatibility").WithTags("Compatibility");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            try { return await next(context); }
            catch (CompatibilityException ex) { return Results.Problem(statusCode: ex.Status, detail: ex.Message); }
        });
        group.MapPost("/calculate", async (CompatibilityRequest request, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new CalculateCompatibility(request.A, request.B), ct)))
            .AllowAnonymous()
            .Produces<CompatibilityReportDto>()
            .ProducesProblem(400);
        group.MapPost("/with/{peerId:guid}", async (Guid peerId, ClaimsPrincipal user,
                CompatibilityPeerCalculator calculator, CancellationToken ct) =>
                Results.Ok(await calculator.Calculate(WsGateway.UserId(user), peerId, ct)))
            .RequireAuthorization()
            .Produces<CompatibilityReportDto>()
            .ProducesProblem(400).ProducesProblem(404);
        return app;
    }
}
