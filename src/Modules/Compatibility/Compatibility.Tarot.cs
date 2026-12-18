using Compatibility.Contracts;

namespace Compatibility.Application;

internal static class TarotModule
{
    public static int BirthCard(DateOnly date)
    {
        var sum = CompatibilityMath.SumDigits(date.Day)
                  + CompatibilityMath.SumDigits(date.Month)
                  + CompatibilityMath.SumDigits(date.Year);
        return CompatibilityMath.Red22(sum);
    }

    public static double Similarity(int cardA, int cardB) => MatrixModule.Similarity(cardA, cardB);

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var cardA = BirthCard(personA.BirthDate);
        var cardB = BirthCard(personB.BirthDate);
        var score = Similarity(cardA, cardB);
        var nameA = CompatibilityTables.ArcanaNames[cardA];
        var nameB = CompatibilityTables.ArcanaNames[cardB];
        var flags = new List<CompatibilityFlagDto>();
        if (score < 40)
            flags.Add(new("warning", "tarot.archetypes_diverge",
                "Архетипы сильно расходятся: разные способы любить и обустраивать быт"));

        var details = new Dictionary<string, object?>
        {
            ["card_a"] = new Dictionary<string, object?> { ["number"] = cardA, ["name"] = nameA },
            ["card_b"] = new Dictionary<string, object?> { ["number"] = cardB, ["name"] = nameB }
        };

        return new ModuleResult("tarot", CompatibilityMath.Round1(score), 1.0,
            $"Карты судьбы: {nameA} и {nameB}.", details, flags.ToArray());
    }
}
