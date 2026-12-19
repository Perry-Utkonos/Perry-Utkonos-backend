using Perry.Api.Chat;
using Perry.Api.Social;
using Perry.Api.Gateway;
using Perry.Api.Auth;
using MediatR;
using Media;
using Microsoft.OpenApi;
using Perry.Api.BackgroundServices;
using Chat.Infrastructure;
using Recommendations.Application;
using Recommendations.Infrastructure;
using Scrapper.Infrastructure;
using Tarot.Application;

var builder = WebApplication.CreateBuilder(args);

var localChatEnabled = builder.Configuration.GetValue<bool>("Chat:Local:Enabled");
var shared = builder.Configuration.GetValue<bool>("Shared:Enabled");
if (shared)
    await SharedDatabase.ConfigureAsync(builder.Configuration, builder.Environment);
else if (localChatEnabled)
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("ChatLocal разрешён только в Development");
    builder.Configuration.AddJsonFile("appsettings.ChatLocal.json", optional: false, reloadOnChange: false)
        .AddEnvironmentVariables().AddCommandLine(args);
    foreach (var module in new[] { "Auth", "Chat", "Scrapper", "Recommendations" })
    {
        if (builder.Configuration.GetConnectionString(module) is not { } connection) continue;
        var db = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (db.Host is not ("127.0.0.1" or "localhost" or "::1"))
            throw new InvalidOperationException("ChatLocal требует локальный PostgreSQL.");
    }
}

var port = builder.Configuration.GetValue("Api:Port", 7000);
builder.WebHost.UseUrls($"http://localhost:{port}");

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Вставьте accessToken из ответа /auth/login или /auth/register."
    });
    options.OperationFilter<AuthSwaggerOperationFilter>();
});

var social = builder.Configuration.GetValue<bool>("Social:Enabled");
var authEnabled = builder.Configuration.GetValue<bool>("Auth:Enabled");
var chatEnabled = builder.Configuration.GetValue<bool>("Chat:Enabled");
var scrapperEnabled = builder.Configuration.GetValue<bool>("Scrapper:Enabled");
var recommendationsEnabled = builder.Configuration.GetValue<bool>("Recommendations:Enabled");
var mediaEnabled = builder.Configuration.GetValue("Media:Enabled", true);
builder.Services.AddSingleton<WsConnectionManager>();
builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<WsConnectionManager>());
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    if (scrapperEnabled)
        cfg.RegisterServicesFromAssembly(typeof(Scrapper.Application.UpdateDailyHoroscopesHandler).Assembly);
    if (recommendationsEnabled)
        cfg.RegisterServicesFromAssembly(typeof(Recommendations.Application.RecommendationsHandlers).Assembly);
    if (social)
    {
        cfg.RegisterServicesFromAssembly(typeof(Tarot.Application.DrawTarotReadingHandler).Assembly);
        cfg.RegisterServicesFromAssembly(typeof(Profiles.Application.ProfileHandlers).Assembly);
        cfg.RegisterServicesFromAssembly(typeof(Matching.Application.MatchingHandlers).Assembly);
    }
    if (chatEnabled)
        cfg.RegisterServicesFromAssembly(typeof(Chat.Application.ChatHandlers).Assembly);
    if (authEnabled)
        cfg.RegisterServicesFromAssembly(typeof(Auth.Application.LoginHandler).Assembly);
});
if (authEnabled)
    builder.Services.AddAuthModule(builder.Configuration, builder.Environment);
if (scrapperEnabled)
{
    var connection = builder.Configuration.GetConnectionString("Scrapper")
        ?? throw new InvalidOperationException("Задайте ConnectionStrings:Scrapper для включения гороскопов.");
    builder.Services.AddScrapper(connection);
}
builder.Services.AddSingleton(sp => new TarotInterpreter(
    new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
    builder.Configuration,
    sp.GetRequiredService<ILogger<TarotInterpreter>>()));
builder.Services.AddScoped<ITarotInterpreter>(sp => sp.GetRequiredService<TarotInterpreter>());
if (recommendationsEnabled)
{
    if (!social || !scrapperEnabled)
        throw new InvalidOperationException("Recommendations требуют включённые Social и Scrapper.");
    var connection = builder.Configuration.GetConnectionString("Recommendations")
        ?? builder.Configuration.GetConnectionString("Scrapper")
        ?? throw new InvalidOperationException("Задайте ConnectionStrings:Recommendations для включения рекомендаций.");
    builder.Services.AddRecommendations(connection);
}

if (mediaEnabled)
    builder.Services.AddMedia(builder.Configuration, builder.Environment);

builder.Services.AddSingleton<UserSessionBuffer>();
builder.Services.AddHostedService<SessionCleanupWorker>();
if (scrapperEnabled && builder.Configuration.GetValue("Scrapper:ScheduleEnabled", true))
    builder.Services.AddHostedService<ScheduleWorker>();

if (chatEnabled)
{
    builder.Services.AddSingleton<PostgresEvents>();
    builder.Services.AddHostedService(sp => sp.GetRequiredService<PostgresEvents>());
    builder.Services.AddChatModule(builder.Configuration, builder.Environment);
}

if (social)
{
    if (!authEnabled || !chatEnabled || builder.Configuration.GetConnectionString("Chat") != builder.Configuration.GetConnectionString("Auth"))
        throw new InvalidOperationException("Profiles и Matching требуют Auth и Chat с общей строкой подключения.");
    builder.Services.AddSocial(builder.Configuration.GetConnectionString("Auth")!);
}
var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Perry.Api v1");
});


if (chatEnabled)
    app.UseWebSockets();
if (authEnabled || chatEnabled)
    app.UseAuthentication();
if (authEnabled)
    app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
if (mediaEnabled)
    app.MapMediaModule();
if (authEnabled)
    app.MapAuthModule();
if (chatEnabled)
{
    app.MapChatModule();
    app.MapWsGateway();
}
if (chatEnabled && (localChatEnabled || shared))
    app.MapLocalChat(shared);

if (chatEnabled && localChatEnabled)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<ChatDbContext>().InitializeLocalSchema();
}

if (authEnabled && builder.Configuration.GetValue<bool>("Auth:Local:Enabled"))
    await app.InitializeLocalAuth();

if (scrapperEnabled && builder.Configuration.GetValue<bool>("Scrapper:Local:Enabled"))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Локальная инициализация Scrapper разрешена только в Development.");
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<HoroscopeDb>().InitializeSchema();
}

if (recommendationsEnabled && builder.Configuration.GetValue<bool>("Recommendations:Local:Enabled"))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Локальная инициализация Recommendations разрешена только в Development.");
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<RecommendationsDb>().InitializeSchema();
}

if (social && builder.Configuration.GetValue<bool>("Auth:Local:Enabled"))
    await app.InitializeSocial();

app.Run();
