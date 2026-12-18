using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Tarot.Application;

public interface ITarotInterpreter
{
    Task<string?> InterpretAsync(string prompt, CancellationToken ct);
}

public sealed class TarotInterpreter(HttpClient httpClient, IConfiguration configuration,
    ILogger<TarotInterpreter> logger) : ITarotInterpreter
{
    public async Task<string?> InterpretAsync(string prompt, CancellationToken ct)
    {
        var baseUrl = configuration["Tarot:Ai:BaseUrl"]?.TrimEnd('/');
        var apiKey = configuration["Tarot:Ai:ApiKey"];
        var model = configuration["Tarot:Ai:Model"];
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(model))
            return null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            var body = new
            {
                model,
                temperature = 0.8,
                max_tokens = 180,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "Ты таролог-консультант в приложении знакомств. Сделай краткое гадание на русском по картам-профилям пары: 2–4 предложения, тепло, без категоричных обещаний, медицинских и финансовых советов."
                    },
                    new { role = "user", content = prompt }
                }
            };
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

            using var response = await httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Tarot AI provider returned status {Status}", (int)response.StatusCode);
                return null;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var text = document.RootElement.GetProperty("choices")[0]
                .GetProperty("message").GetProperty("content").GetString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Tarot AI interpretation failed; using local fallback");
            return null;
        }
    }
}
