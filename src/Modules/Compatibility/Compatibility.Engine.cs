using Compatibility.Contracts;

namespace Compatibility.Application;

internal static class CompatibilityEngine
{
    private static readonly string[] ModuleOrder =
        ["matrix", "synastry", "composite", "pythagoras", "chinese", "numerology", "tarot", "moon_phase", "planetary_day"];

    public static CompatibilityReportDto Calculate(CompatibilityPersonInput? inputA, CompatibilityPersonInput? inputB)
    {
        var personA = PersonData.Parse(inputA, "a");
        var personB = PersonData.Parse(inputB, "b");
        var chartA = AstroMath.BuildChart(personA);
        var chartB = AstroMath.BuildChart(personB);

        var modules = new List<ModuleResult>
        {
            MatrixModule.Compute(personA, personB),
            SynastryModule.Compute(personA, personB, chartA, chartB),
            CompositeModule.Compute(personA, personB, chartA, chartB),
            PythagorasModule.Compute(personA, personB),
            ChineseModule.Compute(personA, personB),
            NumerologyModule.Compute(personA, personB),
            TarotModule.Compute(personA, personB),
            MoonPhaseModule.Compute(personA, personB),
            PlanetaryDayModule.Compute(personA, personB)
        };

        var sumActive = modules.Sum(m => CompatibilityTables.ModuleWeights[m.Id] * m.Confidence);
        var activeWeights = modules.ToDictionary(
            m => m.Id,
            m => CompatibilityTables.ModuleWeights[m.Id] * m.Confidence / sumActive);

        var spheres = new double[4];
        for (var s = 0; s < 4; s++)
        {
            var numerator = 0.0;
            var denominator = 0.0;
            foreach (var module in modules)
            {
                var weight = activeWeights[module.Id];
                var distribution = CompatibilityTables.SphereDistribution[module.Id][s];
                numerator += weight * distribution * module.Score;
                denominator += weight * distribution;
            }
            spheres[s] = denominator > 0 ? numerator / denominator : 50;
        }

        var rawOverall = 0.0;
        for (var s = 0; s < 4; s++) rawOverall += CompatibilityTables.SphereWeights[s] * spheres[s];

        var moduleFlags = modules.SelectMany(m => m.Flags.Select(f => f with { Module = m.Id })).ToList();
        var hasCritical = moduleFlags.Any(f => f.Severity == "critical");
        var cappedOverall = hasCritical ? Math.Min(rawOverall, CompatibilityTables.CriticalCap) : rawOverall;
        var overall = (int)Math.Round(CompatibilityMath.Clamp(cappedOverall, 0, 100), MidpointRounding.AwayFromZero);
        var band = CompatibilityTables.Bands.First(b => overall >= b.Min).Label;

        var completeness = $"L{Math.Min(personA.CompletenessLevel, personB.CompletenessLevel)}";
        var allFlags = new List<CompatibilityFlagDto>();
        if (completeness != "L3")
        {
            allFlags.Add(new("warning", "input.incomplete",
                "Данные рождения неполные: время или место указаны не у всех, поэтому астрологические блоки рассчитаны приближённо.",
                "input"));
        }
        allFlags.AddRange(moduleFlags);

        var confidenceAstro = CompatibilityMath.Round4(
            (0.22 * Math.Min(personA.AstroConfidence().Synastry, personB.AstroConfidence().Synastry)
             + 0.10 * Math.Min(personA.AstroConfidence().Composite, personB.AstroConfidence().Composite)) / 0.32);

        var moduleDtos = modules
            .OrderByDescending(m => activeWeights[m.Id])
            .ThenBy(m => Array.IndexOf(ModuleOrder, m.Id))
            .Select(m => new CompatibilityModuleDto(
                m.Id,
                m.Score,
                CompatibilityMath.Round4(CompatibilityTables.ModuleWeights[m.Id]),
                CompatibilityMath.Round4(activeWeights[m.Id]),
                CompatibilityMath.Round4(m.Confidence),
                m.Summary,
                m.Details,
                m.Flags,
                m.Asymmetry))
            .ToArray();

        var highlights = new List<CompatibilityHighlightDto>();
        foreach (var module in modules)
        {
            if (module.Highlights is { Length: > 0 })
            {
                foreach (var text in module.Highlights)
                    highlights.Add(new CompatibilityHighlightDto(module.Id, text));
            }
            else if (module.Id is "matrix" or "synastry" or "pythagoras" or "chinese" or "numerology" or "tarot")
            {
                highlights.Add(new CompatibilityHighlightDto(module.Id, module.Summary));
            }
        }
        if (overall < 50)
            highlights.Add(new CompatibilityHighlightDto("result",
                "Балл не определяет отношения: это лишь повод обсудить, где вам может быть непросто."));

        var asymModules = modules.Where(m => m.Asymmetry is not null).Select(m => m.Asymmetry!).ToArray();
        double? ScoreFor(bool aToB)
        {
            var scores = asymModules.Select(a => aToB ? a.AtoB.Score : a.BtoA.Score)
                .Where(s => s.HasValue).Select(s => s!.Value).ToArray();
            return scores.Length > 0
                ? CompatibilityMath.Round1(scores.Average())
                : overall;
        }
        string[] NotesFor(bool aToB) => asymModules
            .SelectMany(a => aToB ? a.AtoB.Notes : a.BtoA.Notes)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var asymmetry = new CompatibilityAsymmetryDto(
            new CompatibilityDirectedDto(ScoreFor(true), NotesFor(true)),
            new CompatibilityDirectedDto(ScoreFor(false), NotesFor(false)));

        var result = new CompatibilityResultDto(
            overall,
            band,
            confidenceAstro,
            new CompatibilitySpheresDto(
                (int)Math.Round(CompatibilityMath.Clamp(spheres[0], 0, 100), MidpointRounding.AwayFromZero),
                (int)Math.Round(CompatibilityMath.Clamp(spheres[1], 0, 100), MidpointRounding.AwayFromZero),
                (int)Math.Round(CompatibilityMath.Clamp(spheres[2], 0, 100), MidpointRounding.AwayFromZero),
                (int)Math.Round(CompatibilityMath.Clamp(spheres[3], 0, 100), MidpointRounding.AwayFromZero)),
            moduleDtos,
            allFlags.ToArray(),
            highlights.ToArray(),
            asymmetry,
            CompatibilityTables.Disclaimer);

        return new CompatibilityReportDto(
            CompatibilityTables.Version,
            new CompatibilityInputSummaryDto(personA.ToSummary(), personB.ToSummary(), completeness),
            result);
    }
}
