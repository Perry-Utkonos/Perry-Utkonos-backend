using System.Text.RegularExpressions;

namespace Recommendations.Application;

internal static partial class RecommendationCalculator
{
    private static readonly IReadOnlyDictionary<string, string> Elements =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["aries"] = "Огонь", ["leo"] = "Огонь", ["sagittarius"] = "Огонь",
            ["taurus"] = "Земля", ["virgo"] = "Земля", ["capricorn"] = "Земля",
            ["gemini"] = "Воздух", ["libra"] = "Воздух", ["aquarius"] = "Воздух",
            ["cancer"] = "Вода", ["scorpio"] = "Вода", ["pisces"] = "Вода"
        };

    private static readonly IReadOnlyDictionary<string, string> SignNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["aries"] = "Овен", ["taurus"] = "Телец", ["gemini"] = "Близнецы", ["cancer"] = "Рак",
            ["leo"] = "Лев", ["virgo"] = "Дева", ["libra"] = "Весы", ["scorpio"] = "Скорпион",
            ["sagittarius"] = "Стрелец", ["capricorn"] = "Козерог", ["aquarius"] = "Водолей", ["pisces"] = "Рыбы"
        };

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public static string? NormalizeSign(string? value)
    {
        var sign = value?.Trim().ToLowerInvariant();
        return sign is not null && Elements.ContainsKey(sign) ? sign : null;
    }

    public static int? SignScore(string? mySign, string? peerSign)
    {
        if (mySign is null || peerSign is null) return null;
        var mine = Elements[mySign];
        var peers = Elements[peerSign];
        if (mine == peers) return 90;
        return IsFriendly(mine, peers) ? 75 : 55;
    }

    private static bool IsFriendly(string a, string b) =>
        (a == "Огонь" && b == "Воздух") || (a == "Воздух" && b == "Огонь") ||
        (a == "Земля" && b == "Вода") || (a == "Вода" && b == "Земля");

    public static string NormalizeTag(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = value.Trim().ToLowerInvariant().Replace('ё', 'е');
        text = Whitespace().Replace(text, " ").Trim();
        return text.TrimEnd('.', ',', ';', ':', '!', '?').Trim();
    }

    public static HashSet<string> NormalizeTags(IEnumerable<string>? values)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (values is null) return set;
        foreach (var value in values)
        {
            var tag = NormalizeTag(value);
            if (tag.Length > 0) set.Add(tag);
        }
        return set;
    }

    public static int InterestScore(HashSet<string> mine, HashSet<string> peers, out string[] common)
    {
        common = mine.Intersect(peers, StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray();
        var union = mine.Count + peers.Count - common.Length;
        return union == 0
            ? 0
            : (int)Math.Round(100.0 * common.Length / union, MidpointRounding.AwayFromZero);
    }

    public static int TotalScore(int? signScore, int interestScore)
    {
        var raw = signScore.HasValue
            ? 0.65 * signScore.Value + 0.25 * interestScore + 10
            : 0.9 * interestScore + 10;
        return Math.Clamp((int)Math.Round(raw, MidpointRounding.AwayFromZero), 0, 100);
    }

    public static string BuildSignPhrase(string? mySign, string? peerSign)
    {
        if (mySign is null || peerSign is null)
            return "Знак зодиака указан не у всех участников, поэтому совместимость по стихиям не учитывалась.";

        var mine = Elements[mySign];
        var peers = Elements[peerSign];
        var myName = SignNames[mySign];
        var peerName = SignNames[peerSign];

        if (mine == peers)
            return $"Ваши знаки: {myName} и {peerName}, одна стихия {mine} — сильная совместимость.";
        if (IsFriendly(mine, peers))
            return $"Ваши знаки: {myName} и {peerName}, дружественные стихии {mine} и {peers} — хорошая совместимость.";
        return $"Ваши знаки: {myName} и {peerName}, разные стихии {mine} и {peers} — совместимость требует внимания.";
    }

    public static string BuildReason(string? mySign, string? peerSign, string[] commonTags,
        string? myHoroscopeText, string? peerHoroscopeText)
    {
        var parts = new List<string>
        {
            BuildSignPhrase(mySign, peerSign),
            commonTags.Length > 0
                ? $"Общие интересы и цели: {string.Join(", ", commonTags.Take(5))}."
                : "Общих интересов и целей в анкетах не найдено."
        };

        if (mySign is null)
        {
            parts.Add("Гороскоп недоступен: в анкете не указан знак зодиака.");
        }
        else
        {
            var own = Clip(myHoroscopeText, 120);
            if (own.Length > 0)
            {
                parts.Add($"Гороскоп на сегодня: {EnsureSentenceEnd(own)}");
            }
            else
            {
                var peer = Clip(peerHoroscopeText, 120);
                parts.Add(peer.Length > 0
                    ? $"Гороскоп партнёра на сегодня: {EnsureSentenceEnd(peer)}"
                    : "Гороскоп на сегодня пока недоступен.");
            }
        }

        var reason = string.Join(" ", parts);
        return reason.Length <= 600 ? reason : Clip(reason, 600);
    }

    private static string Clip(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = Whitespace().Replace(value, " ").Trim();
        if (text.Length <= maxLength) return text;

        var cut = text[..maxLength];
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace >= maxLength / 2) cut = cut[..lastSpace];
        return cut.TrimEnd() + "…";
    }

    private static string EnsureSentenceEnd(string text) =>
        text.Length > 0 && (text[^1] is '.' or '…' or '!' or '?') ? text : text + ".";
}
