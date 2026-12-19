using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Scrapper.Application;

namespace Scrapper.Infrastructure;

public sealed partial class HoroscopeParser(HttpClient httpClient, IConfiguration configuration) : IHoroscopeParser
{
    private const int MaxLength = 4000;

    [GeneratedRegex(@"<main[^>]*itemprop\s*=\s*[""']articleBody[""'][^>]*>(.*?)</main>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ArticleBody();

    [GeneratedRegex(@"<article[^>]*>(.*?)</article>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Article();

    [GeneratedRegex(@"<p[^>]*>(.*?)</p>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Paragraph();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public async Task<string> FetchHoroscopeAsync(string zodiacSign, CancellationToken ct = default)
    {
        var baseUrl = configuration["Scrapper:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "https://horo.mail.ru";
        var url = $"{baseUrl.TrimEnd('/')}/prediction/{Uri.EscapeDataString(zodiacSign)}/today/";

        using var response = await httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync(ct);

        var paragraphs = Extract(html);
        if (paragraphs.Count == 0)
            throw new InvalidOperationException($"Не удалось найти текст гороскопа на странице {url}.");

        var text = string.Join("\n\n", paragraphs);
        return text.Length <= MaxLength ? text : text[..MaxLength].TrimEnd();
    }

    private static List<string> Extract(string html)
    {
        var container = Match(ArticleBody(), html) ?? Match(Article(), html);
        if (container is null) return [];

        var paragraphs = new List<string>();
        foreach (Match match in Paragraph().Matches(container))
        {
            var text = Clean(match.Groups[1].Value);
            if (text.Length >= 20) paragraphs.Add(text);
            if (paragraphs.Count >= 10) break;
        }

        return paragraphs;
    }

    private static string? Match(Regex regex, string html)
    {
        var match = regex.Match(html);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string Clean(string html) =>
        Whitespace().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " ").Trim();
}
