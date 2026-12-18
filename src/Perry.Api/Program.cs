using Perry.Api.Chat;
using Perry.Api.Social;
using Perry.Api.Gateway;
using Perry.Api.Auth;
using MediatR;
using Microsoft.OpenApi;
using Perry.Api.BackgroundServices;

var builder = WebApplication.CreateBuilder(args);

var localChatEnabled = builder.Configuration.GetValue<bool>("Chat:Local:Enabled");
if (localChatEnabled)
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("ChatLocal разрешён только в Development");
    builder.Configuration.AddJsonFile("appsettings.ChatLocal.json", optional: false, reloadOnChange: false)
        .AddEnvironmentVariables().AddCommandLine(args);
}

builder.WebHost.UseUrls("http://localhost:7000");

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
builder.Services.AddSingleton<WsConnectionManager>();
builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<WsConnectionManager>());
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(Program).Assembly);
    cfg.RegisterServicesFromAssembly(typeof(Scrapper.Application.UpdateDailyHoroscopesHandler).Assembly);
    if (social)
    {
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

builder.Services.AddSingleton<UserSessionBuffer>();
builder.Services.AddHostedService<SessionCleanupWorker>();
builder.Services.AddSingleton<TaskQueue>();
builder.Services.AddHostedService<ScheduleWorker>();

if (chatEnabled)
    builder.Services.AddChatModule(builder.Configuration, builder.Environment);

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
if (authEnabled)
    app.MapAuthModule();
if (chatEnabled)
{
    app.MapChatModule();
    app.MapWsGateway();
}
if (chatEnabled && localChatEnabled)
    app.MapLocalChat();

if (authEnabled && builder.Configuration.GetValue<bool>("Auth:Local:Enabled"))
    await app.InitializeLocalAuth();

if (social)
{
    if (builder.Configuration.GetValue<bool>("Auth:Local:Enabled"))
        await app.InitializeSocial();

}
app.Run();
