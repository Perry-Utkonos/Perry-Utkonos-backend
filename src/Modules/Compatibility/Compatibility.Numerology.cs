namespace Compatibility.Application;

internal static class NumerologyModule
{
    public static int LifePath(DateOnly date) =>
        CompatibilityMath.Red9(CompatibilityMath.Red9(date.Day) + CompatibilityMath.Red9(date.Month) + CompatibilityMath.Red9(date.Year));

    public static int BirthDay(DateOnly date) => CompatibilityMath.Red9(date.Day);

    public static (int Expression, int SoulUrge) NameNumbers(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return (0, 0);
        var expression = 0;
        var soul = 0;
        foreach (var ch in name.ToUpperInvariant())
        {
            if (!CompatibilityTables.LetterValues.TryGetValue(ch, out var value)) continue;
            expression += value;
            if (CompatibilityTables.Vowels.Contains(ch)) soul += value;
        }
        return (expression > 0 ? CompatibilityMath.Red9(expression) : 0,
            soul > 0 ? CompatibilityMath.Red9(soul) : 0);
    }

    public static int Table(int x, int y) => CompatibilityTables.NumerologyTable[x - 1, y - 1];

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var lpA = LifePath(personA.BirthDate);
        var lpB = LifePath(personB.BirthDate);
        var bdA = BirthDay(personA.BirthDate);
        var bdB = BirthDay(personB.BirthDate);
        var nameA = NameNumbers(personA.Name);
        var nameB = NameNumbers(personB.Name);
        var namesUsed = nameA.Expression > 0 && nameA.SoulUrge > 0 && nameB.Expression > 0 && nameB.SoulUrge > 0;

        double score;
        if (namesUsed)
        {
            score = 0.45 * Table(lpA, lpB) + 0.30 * Table(nameA.Expression, nameB.Expression)
                    + 0.25 * Table(nameA.SoulUrge, nameB.SoulUrge);
        }
        else
        {
            score = 0.70 * Table(lpA, lpB) + 0.30 * Table(bdA, bdB);
        }

        var details = new Dictionary<string, object?>
        {
            ["life_path"] = new Dictionary<string, object?> { ["a"] = lpA, ["b"] = lpB, ["score"] = Table(lpA, lpB) },
            ["birth_day"] = new Dictionary<string, object?> { ["a"] = bdA, ["b"] = bdB, ["score"] = Table(bdA, bdB) }
        };
        if (namesUsed)
        {
            details["expression"] = new Dictionary<string, object?>
                { ["a"] = nameA.Expression, ["b"] = nameB.Expression, ["score"] = Table(nameA.Expression, nameB.Expression) };
            details["soul_urge"] = new Dictionary<string, object?>
                { ["a"] = nameA.SoulUrge, ["b"] = nameB.SoulUrge, ["score"] = Table(nameA.SoulUrge, nameB.SoulUrge) };
        }
        var summary = namesUsed
            ? $"Числа пути {lpA} и {lpB}, выражения {nameA.Expression} и {nameB.Expression}, души {nameA.SoulUrge} и {nameB.SoulUrge}."
            : $"Числа жизненного пути {lpA} и {lpB}, дня рождения {bdA} и {bdB}. Имена не учтены.";

        return new ModuleResult("numerology", score, 1.0, summary, details, []);
    }
}
