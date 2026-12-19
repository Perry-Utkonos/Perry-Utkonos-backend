using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Media;

public static class MediaModuleExtensions
{
    public static IServiceCollection AddMedia(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddSingleton(new MediaStorage(configuration, environment));
        return services;
    }

    public static IEndpointRouteBuilder MapMediaModule(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/media/upload", async (IFormFile? file, MediaStorage storage, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await storage.SaveAsync(file, ct));
            }
            catch (MediaException ex)
            {
                return Results.Problem(statusCode: ex.Status, detail: ex.Message);
            }
        }).RequireAuthorization().WithTags("Media").DisableAntiforgery();

        app.MapGet("/images/{name}", (string name, MediaStorage storage) =>
        {
            return storage.Find(name) is { } found
                ? Results.File(found.Path, found.ContentType)
                : Results.NotFound();
        }).AllowAnonymous().WithTags("Media");

        return app;
    }
}
