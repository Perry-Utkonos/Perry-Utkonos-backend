using System.Text.Json;
using Compatibility.Contracts;
using Perry.Api.Compatibility;
using Chat.Application;
using Chat.Contracts;
using Matching.Contracts;
using Profiles.Contracts;
using Recommendations.Application;
using Recommendations.Contracts;
using Tarot.Contracts;
using Scrapper.Contracts;
using Perry.Api.Social;
using MediatR;

namespace Perry.Api.Gateway;

internal static class WsRouter
{
    private sealed record Frame(string Type, string RequestId, JsonElement Payload);
    private sealed record Peer(Guid PeerId);
    private sealed record Feed(int Limit = 20, int Offset = 0);
    private sealed record Dialog(Guid ConversationId);
    private sealed record History(Guid ConversationId, long? Before, long? After, int Limit = 50);
    private sealed record Send(Guid ConversationId, Guid ClientMessageId, string Body);
    private sealed record Read(Guid ConversationId, long Sequence);
    private sealed record TarotDraw(Guid ConversationId, string? Question = null);
    private sealed record RecommendationsQuery(DateOnly? Date = null);

    public static async Task<object> Route(ReadOnlyMemory<byte> json, Guid actor, IServiceScopeFactory scopes,
        ILogger log, CancellationToken ct)
    {
        string? requestId = null;
        object Error(int status, string detail) => new { type = "error", requestId, status, detail };
        try
        {
            var frame = JsonSerializer.Deserialize<Frame>(json.Span, JsonSerializerOptions.Web);
            if (frame is null || string.IsNullOrWhiteSpace(frame.RequestId) || frame.RequestId.Length > 100)
                return Error(400, "Укажите requestId длиной до 100 символов.");
            requestId = frame.RequestId;
            T Payload<T>() where T : class => frame.Payload.ValueKind == JsonValueKind.Object
                ? frame.Payload.Deserialize<T>(JsonSerializerOptions.Web) ?? throw new JsonException()
                : throw new JsonException();

            // Never reuse a scoped DbContext for the lifetime of a WebSocket.
            await using var scope = scopes.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var social = scope.ServiceProvider.GetService<SocialActions>();
            if (social is null && (frame.Type?.StartsWith("profiles.") == true || frame.Type?.StartsWith("matching.") == true))
                return Error(404, "Модули анкет и мэтчей выключены.");
            object? payload;
            switch (frame.Type)
            {
                case "profiles.me":
                    payload = await sender.Send(new GetMyProfile(actor), ct);
                    break;
                case "profiles.get":
                    payload = await sender.Send(new GetProfile(actor, Payload<Peer>().PeerId), ct);
                    break;
                case "profiles.update":
                    payload = await sender.Send(new UpdateProfile(actor, Payload<ProfileChanges>()), ct);
                    break;
                case "matching.feed":
                    var feed = frame.Payload.ValueKind == JsonValueKind.Undefined ? new Feed() : Payload<Feed>();
                    payload = await sender.Send(new GetFeed(actor, feed.Limit, feed.Offset), ct);
                    break;
                case "matching.list":
                    payload = await sender.Send(new GetMatches(actor), ct);
                    break;
                case "matching.likes":
                    payload = await sender.Send(new GetLikes(actor), ct);
                    break;
                case "matching.like":
                case "matching.pass":
                case "matching.unmatch":
                case "matching.block":
                case "matching.unblock":
                    payload = await social!.Apply(actor, Payload<Peer>().PeerId, frame.Type["matching.".Length..], ct);
                    break;
                case "chat.list":
                    payload = await sender.Send(new ListConversations(actor), ct);
                    break;
                case "chat.create":
                    payload = await sender.Send(new CreateConversation(actor, Payload<CreateRequest>().PeerId), ct);
                    break;
                case "chat.history":
                    var h = Payload<History>();
                    payload = await sender.Send(new GetHistory(actor, h.ConversationId, h.Before, h.After, h.Limit), ct);
                    break;
                case "chat.send":
                    var m = Payload<Send>();
                    payload = await sender.Send(new SendMessage(actor, m.ConversationId, new(m.ClientMessageId, m.Body)), ct);
                    break;
                case "chat.read":
                    var r = Payload<Read>();
                    await sender.Send(new MarkRead(actor, r.ConversationId, r.Sequence), ct);
                    payload = null;
                    break;
                case "chat.reads":
                    payload = await sender.Send(new GetReads(actor, Payload<Dialog>().ConversationId), ct);
                    break;
                case "tarot.draw":
                    if (social is null) return Error(404, "Таро требует включённых анкет и мэтчей.");
                    var draw = Payload<TarotDraw>();
                    payload = await sender.Send(new DrawTarotReading(actor, draw.ConversationId, draw.Question), ct);
                    break;
                case "compatibility.calculate":
                    var compatibility = Payload<CompatibilityRequest>();
                    payload = await sender.Send(new CalculateCompatibility(compatibility.A, compatibility.B), ct);
                    break;
                case "compatibility.peer":
                    payload = await scope.ServiceProvider.GetRequiredService<CompatibilityPeerCalculator>()
                        .Calculate(actor, Payload<Peer>().PeerId, ct);
                    break;
                case "recommendations.daily":
                    if (scope.ServiceProvider.GetService<IRecommendationStore>() is null)
                        return Error(404, "Модуль рекомендаций выключен.");
                    var daily = frame.Payload.ValueKind == JsonValueKind.Object
                        ? Payload<RecommendationsQuery>() : new RecommendationsQuery();
                    payload = await sender.Send(new GetRecommendations(actor, daily.Date), ct);
                    break;
                case "recommendations.rebuild":
                    if (scope.ServiceProvider.GetService<IRecommendationStore>() is null)
                        return Error(404, "Модуль рекомендаций выключен.");
                    var rebuild = frame.Payload.ValueKind == JsonValueKind.Object
                        ? Payload<RecommendationsQuery>() : new RecommendationsQuery();
                    if (rebuild.Date is { } day && day != HoroscopeDay.Today)
                        return Error(400, "Пересчёт доступен только за сегодня по Москве.");
                    payload = await sender.Send(new RebuildMyRecommendations(actor, rebuild.Date), ct);
                    break;
                default:
                    return Error(400, "Неизвестный тип команды.");
            }
            return new { type = "result", requestId, payload };
        }
        catch (JsonException) { return Error(400, "Некорректный JSON или параметры команды."); }
        catch (ProfileException ex) { return Error(ex.Status, ex.Message); }
        catch (MatchingException ex) { return Error(ex.Status, ex.Message); }
        catch (ChatException ex) { return Error(ex.Status, ex.Message); }
        catch (TarotException ex) { return Error(ex.Status, ex.Message); }
        catch (CompatibilityException ex) { return Error(ex.Status, ex.Message); }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogError(ex, "WebSocket command failed");
            return Error(500, "Ошибка выполнения команды.");
        }
    }
}
