using Compatibility.Contracts;

namespace Compatibility.Application;

internal sealed record ModuleResult(
    string Id,
    double Score,
    double Confidence,
    string Summary,
    Dictionary<string, object?> Details,
    CompatibilityFlagDto[] Flags,
    CompatibilityAsymmetryDto? Asymmetry = null,
    string[]? Highlights = null);

internal static class MatrixModule
{
    private static readonly string[] PersonalKeys =
    [
        "A", "B", "C", "D", "E", "AB", "BC", "CD", "DA",
        "A_in", "A_out", "B_in", "B_out", "C_in", "C_out", "D_in", "D_out",
        "AB_in", "AB_out", "BC_in", "BC_out", "CD_in", "CD_out", "DA_in", "DA_out",
        "bal", "heart", "money_mid"
    ];

    private static readonly string[] ExternalKeys = ["A", "B", "C", "D", "AB", "BC", "CD", "DA"];

    public static Dictionary<string, int> Personal(DateOnly date)
    {
        var a = CompatibilityMath.Red22(date.Day);
        var b = CompatibilityMath.Red22(date.Month);
        var c = CompatibilityMath.Red22(CompatibilityMath.SumDigits(date.Year));
        var d = CompatibilityMath.Red22(a + b + c);
        var e = CompatibilityMath.Red22(a + b + c + d);
        var result = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["A"] = a, ["B"] = b, ["C"] = c, ["D"] = d, ["E"] = e,
            ["AB"] = CompatibilityMath.Red22(a + b),
            ["BC"] = CompatibilityMath.Red22(b + c),
            ["CD"] = CompatibilityMath.Red22(c + d),
            ["DA"] = CompatibilityMath.Red22(d + a)
        };
        foreach (var key in ExternalKeys)
        {
            var inner = CompatibilityMath.Red22(result[key] + e);
            result[$"{key}_in"] = inner;
            result[$"{key}_out"] = CompatibilityMath.Red22(result[key] + inner);
        }
        var cIn = CompatibilityMath.Red22(c + e);
        var dIn = CompatibilityMath.Red22(d + e);
        var bal = CompatibilityMath.Red22(cIn + dIn);
        result["C_in"] = cIn;
        result["D_in"] = dIn;
        result["bal"] = bal;
        result["heart"] = CompatibilityMath.Red22(dIn + bal);
        result["money_mid"] = CompatibilityMath.Red22(cIn + bal);
        return result;
    }

    public static Dictionary<string, int> Pair(Dictionary<string, int> a, Dictionary<string, int> b)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var key in PersonalKeys)
            result[$"{key}_pair"] = CompatibilityMath.Red22(a[key] + b[key]);
        return result;
    }

    public static double Favor(int arcana)
    {
        var p = CompatibilityTables.ArcanaProfiles[arcana];
        return 0.25 * p[0] + 0.30 * p[1] + 0.25 * p[2] + 0.20 * p[3];
    }

    public static double Similarity(int arcanaA, int arcanaB)
    {
        var pa = CompatibilityTables.ArcanaProfiles[arcanaA];
        var pb = CompatibilityTables.ArcanaProfiles[arcanaB];
        var mean = 0.0;
        for (var i = 0; i < 4; i++) mean += Math.Abs(pa[i] - pb[i]);
        mean /= 4.0;
        return CompatibilityMath.Clamp(100 - 2.2 * mean, 0, 100);
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var personalA = Personal(personA.BirthDate);
        var personalB = Personal(personB.BirthDate);
        var pair = Pair(personalA, personalB);

        var coupleScore = 0.0;
        foreach (var (position, weight) in CompatibilityTables.MatrixCoupleWeights)
            coupleScore += weight * Favor(pair[position]);

        var personalSim = 0.0;
        foreach (var (position, weight) in CompatibilityTables.MatrixPersonalWeights)
            personalSim += weight * Similarity(personalA[position], personalB[position]);

        var score = CompatibilityMath.Clamp(0.70 * coupleScore + 0.30 * personalSim, 0, 100);
        var flags = new List<CompatibilityFlagDto>();
        var ePair = pair["E_pair"];
        var heartPair = pair["heart_pair"];
        var dPair = pair["D_pair"];

        if (ePair == 16 || heartPair == 16)
            flags.Add(new("critical", "matrix.tower_center", "Башня в центре или сердце союза: высокая турбулентность"));
        if (ePair is 15 or 18 || heartPair is 15 or 18)
            flags.Add(new("warning", "matrix.dependency_illusion", "Зона зависимости или иллюзий: нужна ясность"));
        if (dPair is 15 or 16)
            flags.Add(new("warning", "matrix.hard_tasks", "Сложные задачи союза"));
        if (coupleScore < 40)
            flags.Add(new("warning", "matrix.weak_support", "Мало конструктивных опор в парной матрице"));

        var centerName = CompatibilityTables.ArcanaNames[ePair];
        var details = new Dictionary<string, object?>
        {
            ["couple_score"] = CompatibilityMath.Round4(coupleScore),
            ["personal_similarity"] = CompatibilityMath.Round4(personalSim),
            ["pair_positions"] = pair,
            ["personal_a"] = personalA,
            ["personal_b"] = personalB,
            ["center_arcana"] = new Dictionary<string, object?> { ["number"] = ePair, ["name"] = centerName },
            ["heart_arcana"] = new Dictionary<string, object?>
                { ["number"] = heartPair, ["name"] = CompatibilityTables.ArcanaNames[heartPair] }
        };

        return new ModuleResult(
            "matrix",
            CompatibilityMath.Round1(score),
            1.0,
            $"Центр пары — {ePair} ({centerName}), сердце — {heartPair} ({CompatibilityTables.ArcanaNames[heartPair]}).",
            details,
            flags.ToArray());
    }
}
