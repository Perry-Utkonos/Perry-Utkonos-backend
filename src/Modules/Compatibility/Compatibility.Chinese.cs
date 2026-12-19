using System.Globalization;
using Compatibility.Contracts;

namespace Compatibility.Application;

internal sealed record ChineseYearInfo(int Year, int Animal, string Element, string Polarity, DateOnly? CnyDate, bool Approximate);

internal static class ChineseModule
{
    private static readonly int[] Generation = [1, 2, 3, 4, 0]; // Wood -> Fire -> Earth -> Metal -> Water -> Wood
    private static readonly int[] Control = [2, 4, 0, 1, 3];     // Wood -> Earth -> Water -> Fire -> Metal -> Wood

    private static readonly int[][] Trines = [[0, 4, 8], [1, 5, 9], [2, 6, 10], [3, 7, 11]];
    private static readonly (int A, int B, int Score, string Name)[] Relations =
    [
        (0, 1, 95, "harmony"), (2, 11, 95, "harmony"), (3, 10, 95, "harmony"),
        (4, 9, 95, "harmony"), (5, 8, 95, "harmony"), (6, 7, 95, "harmony"),
        (0, 7, 48, "harm"), (1, 6, 48, "harm"), (2, 5, 48, "harm"),
        (3, 4, 48, "harm"), (8, 11, 48, "harm"), (9, 10, 48, "harm"),
        (0, 6, 35, "clash"), (1, 7, 35, "clash"), (2, 8, 35, "clash"),
        (3, 9, 35, "clash"), (4, 10, 35, "clash"), (5, 11, 35, "clash")
    ];

    public static DateOnly ChineseNewYear(int year) => ChineseNewYear(year, out _);

    private static DateOnly ChineseNewYear(int year, out bool approximate)
    {
        approximate = false;
        if (year == 1900) return new DateOnly(1900, 1, 31);
        try
        {
            var calendar = new ChineseLunisolarCalendar();
            var start = new DateTime(year, 1, 15);
            if (start < calendar.MinSupportedDateTime) start = calendar.MinSupportedDateTime;
            var end = new DateTime(year, 2, 25);
            if (end > calendar.MaxSupportedDateTime) end = calendar.MaxSupportedDateTime;
            for (var day = start; day <= end && day.Year == year; day = day.AddDays(1))
            {
                if (calendar.GetMonth(day) == 1 && calendar.GetDayOfMonth(day) == 1)
                    return DateOnly.FromDateTime(day);
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            // ниже сработает фолбэк 4 февраля
        }
        approximate = true;
        return new DateOnly(year, 2, 4);
    }

    public static ChineseYearInfo ForDate(DateOnly date)
    {
        var cny = ChineseNewYear(date.Year, out var approximate);
        var cnyYear = date >= cny ? date.Year : date.Year - 1;
        if (date.Year == 1900 && date < cny) cnyYear = 1899;
        return Info(cnyYear, date.Year == 1900 || approximate ? cny : null, approximate);
    }

    private static ChineseYearInfo Info(int year, DateOnly? knownCny = null, bool approximate = false)
    {
        var animal = ((year - 4) % 12 + 12) % 12;
        var elementRaw = ((year - 4) % 10 + 10) % 10;
        var element = CompatibilityTables.ChineseElements[elementRaw / 2];
        var polarity = year % 2 == 0 ? "Yang" : "Yin";
        return new ChineseYearInfo(year, animal, element, polarity, knownCny, approximate);
    }

    public static (int Score, string Relation) AnimalScore(int a, int b)
    {
        foreach (var (x, y, score, name) in Relations)
        {
            if (name == "harmony" && ((a == x && b == y) || (a == y && b == x))) return (score, name);
        }
        if (a != b && Trines.Any(g => g.Contains(a) && g.Contains(b))) return (88, "trine");
        if (a == b) return (72, "same");
        foreach (var (x, y, score, name) in Relations)
        {
            if (name is "harm" or "clash" && ((a == x && b == y) || (a == y && b == x))) return (score, name);
        }
        return (62, "neutral");
    }

    private static int ElementIndex(string element) => Array.IndexOf(CompatibilityTables.ChineseElements, element);

    public static int ElementAdjustment(string a, string b)
    {
        var ia = ElementIndex(a);
        var ib = ElementIndex(b);
        if (ia == ib) return 2;
        if (Generation[ia] == ib || Generation[ib] == ia) return 6;
        if (Control[ia] == ib || Control[ib] == ia) return -6;
        return 0;
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var a = ForDate(personA.BirthDate);
        var b = ForDate(personB.BirthDate);
        var (animalScore, relation) = AnimalScore(a.Animal, b.Animal);
        var elementAdj = ElementAdjustment(a.Element, b.Element);
        var polarityAdj = a.Polarity != b.Polarity ? 2 : 0;
        var score = CompatibilityMath.Clamp(animalScore + elementAdj + polarityAdj, 0, 100);

        var flags = new List<CompatibilityFlagDto>();
        if (animalScore == 35 && elementAdj == -6)
            flags.Add(new("warning", "chinese.clash_control",
                "Столкновение животных усилено контролем стихий: тема для осознанных договорённостей"));

        var animalA = CompatibilityTables.ChineseAnimals[a.Animal];
        var animalB = CompatibilityTables.ChineseAnimals[b.Animal];
        var details = new Dictionary<string, object?>
        {
            ["a"] = new Dictionary<string, object?>
            {
                ["cny_year"] = a.Year, ["animal"] = animalA, ["animal_index"] = a.Animal,
                ["element"] = a.Element, ["polarity"] = a.Polarity
            },
            ["b"] = new Dictionary<string, object?>
            {
                ["cny_year"] = b.Year, ["animal"] = animalB, ["animal_index"] = b.Animal,
                ["element"] = b.Element, ["polarity"] = b.Polarity
            },
            ["relation"] = relation,
            ["animal_score"] = animalScore,
            ["element_adjustment"] = elementAdj,
            ["polarity_adjustment"] = polarityAdj
        };

        return new ModuleResult(
            "chinese",
            score,
            1.0,
            $"{animalA} ({a.Element}) и {animalB} ({b.Element}): животные {animalScore}, стихии {elementAdj:+0;-0;0}, полярность {polarityAdj:+0;-0;0}.",
            details,
            flags.ToArray());
    }
}
