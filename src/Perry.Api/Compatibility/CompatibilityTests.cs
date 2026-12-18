using System.Text.Json;
using Compatibility.Application;
using Compatibility.Contracts;
using Xunit;

namespace Compatibility.Tests;

public class CompatibilityTests
{
    private static CompatibilityPersonInput Person(string date, string? time = null, string? tz = null,
        double? lat = null, double? lon = null, string? name = null, string? accuracy = null) =>
        new(date, time, accuracy, tz,
            lat.HasValue && lon.HasValue ? new CompatibilityPlaceInput("test", lat, lon) : null, name);

    [Theory]
    [InlineData(22, 22)]
    [InlineData(29, 11)]
    [InlineData(44, 8)]
    [InlineData(46, 10)]
    public void Red22Tests(int input, int expected) => Assert.Equal(expected, CompatibilityMath.Red22(input));

    [Theory]
    [InlineData(1990, 1)]
    [InlineData(15, 6)]
    public void Red9Tests(int input, int expected) => Assert.Equal(expected, CompatibilityMath.Red9(input));

    [Fact]
    public void Matrix_PersonalKnownVectors()
    {
        var first = MatrixModule.Personal(new DateOnly(1991, 7, 15));
        Assert.Equal(15, first["A"]);
        Assert.Equal(7, first["B"]);
        Assert.Equal(20, first["C"]);
        Assert.Equal(6, first["D"]);
        Assert.Equal(12, first["E"]);
        Assert.Equal(22, first["AB"]);
        Assert.Equal(9, first["BC"]);
        Assert.Equal(8, first["CD"]);
        Assert.Equal(21, first["DA"]);
        Assert.Equal(5, first["C_in"]);
        Assert.Equal(18, first["D_in"]);
        Assert.Equal(5, first["bal"]);
        Assert.Equal(5, first["heart"]);
        Assert.Equal(10, first["money_mid"]);

        var second = MatrixModule.Personal(new DateOnly(2002, 11, 25));
        Assert.Equal(7, second["A"]);
        Assert.Equal(11, second["B"]);
        Assert.Equal(4, second["C"]);
        Assert.Equal(22, second["D"]);
        Assert.Equal(8, second["E"]);
        Assert.Equal(18, second["AB"]);
        Assert.Equal(15, second["BC"]);
        Assert.Equal(8, second["CD"]);
        Assert.Equal(11, second["DA"]);
        Assert.Equal(12, second["C_in"]);
        Assert.Equal(3, second["D_in"]);
        Assert.Equal(15, second["bal"]);
        Assert.Equal(18, second["heart"]);
        Assert.Equal(9, second["money_mid"]);
    }

    [Fact]
    public void Matrix_PairKnownVector()
    {
        var a = MatrixModule.Personal(new DateOnly(2002, 11, 25));
        var b = MatrixModule.Personal(new DateOnly(1999, 3, 12));
        Assert.Equal(12, b["A"]);
        Assert.Equal(3, b["B"]);
        Assert.Equal(10, b["C"]);
        Assert.Equal(7, b["D"]);
        Assert.Equal(5, b["E"]);
        Assert.Equal(15, b["AB"]);
        Assert.Equal(13, b["BC"]);
        Assert.Equal(17, b["CD"]);
        Assert.Equal(19, b["DA"]);
        Assert.Equal(15, b["C_in"]);
        Assert.Equal(12, b["D_in"]);
        Assert.Equal(9, b["bal"]);
        Assert.Equal(21, b["heart"]);
        Assert.Equal(6, b["money_mid"]);

        var pair = MatrixModule.Pair(a, b);
        Assert.Equal(19, pair["A_pair"]);
        Assert.Equal(14, pair["B_pair"]);
        Assert.Equal(14, pair["C_pair"]);
        Assert.Equal(11, pair["D_pair"]);
        Assert.Equal(13, pair["E_pair"]);
        Assert.Equal(6, pair["AB_pair"]);
        Assert.Equal(10, pair["BC_pair"]);
        Assert.Equal(7, pair["CD_pair"]);
        Assert.Equal(3, pair["DA_pair"]);
        Assert.Equal(9, pair["C_in_pair"]);
        Assert.Equal(15, pair["D_in_pair"]);
        Assert.Equal(6, pair["bal_pair"]);
        Assert.Equal(12, pair["heart_pair"]);
        Assert.Equal(15, pair["money_mid_pair"]);

        var module = MatrixModule.Compute(
            PersonData.Parse(Person("2002-11-25"), "a"),
            PersonData.Parse(Person("1999-03-12"), "b"));
        Assert.Equal(67.925, (double)module.Details["couple_score"]!, 3);
        Assert.Equal(72.775, (double)module.Details["personal_similarity"]!, 3);
        Assert.Equal(69.4, module.Score, 1);
        Assert.Empty(module.Flags);
    }

    [Fact]
    public void Pythagoras_KnownVectors()
    {
        var a = PythagorasModule.Analyze(new DateOnly(1972, 4, 15));
        Assert.Equal((29, 11, 27, 9), (a.N1, a.N2, a.N3, a.N4));
        Assert.Equal([4, 3, 0, 1, 1, 0, 2, 0, 3], a.Cells());

        var b = PythagorasModule.Analyze(new DateOnly(1973, 9, 6));
        Assert.Equal((35, 8, 23, 5), (b.N1, b.N2, b.N3, b.N4));
        Assert.Equal([1, 1, 3, 0, 2, 1, 1, 1, 2], b.Cells());

        var module = PythagorasModule.Compute(
            PersonData.Parse(Person("1972-04-15"), "a"),
            PersonData.Parse(Person("1973-09-06"), "b"));
        Assert.Equal(84.0, (double)module.Details["cells_score"]!, 1);
        Assert.Equal(78.8235, (double)module.Details["lines_score"]!, 3);
        Assert.Equal(82.2, module.Score, 1);
    }

    [Fact]
    public void Chinese_KnownVectors()
    {
        var a = ChineseModule.ForDate(new DateOnly(1984, 6, 15));
        var b = ChineseModule.ForDate(new DateOnly(1985, 6, 15));
        Assert.Equal("Wood", a.Element);
        Assert.Equal("Yang", a.Polarity);
        Assert.Equal(0, a.Animal);
        Assert.Equal("Wood", b.Element);
        Assert.Equal("Yin", b.Polarity);
        Assert.Equal(1, b.Animal);

        var module = ChineseModule.Compute(
            PersonData.Parse(Person("1984-06-15"), "a"),
            PersonData.Parse(Person("1985-06-15"), "b"));
        Assert.Equal(99, module.Score);

        // за день до китайского нового года ещё предыдущее животное
        var before = ChineseModule.ForDate(new DateOnly(1984, 2, 1));
        var newYear = ChineseModule.ForDate(new DateOnly(1984, 2, 2));
        Assert.Equal(1983, before.Year);
        Assert.Equal(11, before.Animal);
        Assert.Equal(1984, newYear.Year);
        Assert.Equal(0, newYear.Animal);
    }

    [Fact]
    public void Numerology_KnownVectors()
    {
        Assert.Equal(4, NumerologyModule.LifePath(new DateOnly(1990, 6, 15)));
        Assert.Equal(85, NumerologyModule.Table(4, 6));
        Assert.Equal((2, 2), NumerologyModule.NameNumbers("Иван"));
    }

    [Fact]
    public void Tarot_KnownVector()
    {
        Assert.Equal(11, TarotModule.BirthCard(new DateOnly(1990, 12, 25)));
        Assert.Equal("Сила", CompatibilityTables.ArcanaNames[11]);
    }

    [Fact]
    public void Synastry_AspectFormula()
    {
        var boundary = AstroMath.FindAspect(10, 121, "Sun", "Moon");
        Assert.NotNull(boundary);
        Assert.Equal("trine", boundary!.Aspect.Name);
        Assert.Equal(9, boundary.Error, 4);
        Assert.Equal(0, boundary.Strength, 4);

        Assert.Null(AstroMath.FindAspect(350, 10, "Sun", "Moon"));
    }

    [Fact]
    public void Composite_MidpointFormula()
    {
        Assert.Equal(0, CompositeModule.Midpoint(350, 10), 4);
    }

    [Fact]
    public void MoonPhase_KnownVectors()
    {
        var newMoon = new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc);
        var fullMoon = new DateTime(2000, 1, 21, 4, 40, 0, DateTimeKind.Utc);
        Assert.Equal(0, MoonPhaseModule.PhaseIndex(AstroMath.Jd(newMoon)));
        Assert.Equal(4, MoonPhaseModule.PhaseIndex(AstroMath.Jd(fullMoon)));
    }

    [Fact]
    public void PlanetaryDay_KnownVector()
    {
        Assert.Equal("Saturn", PlanetaryDayModule.PlanetForDate(new DateOnly(2000, 1, 1)));
    }

    [Fact]
    public void FullReport_L1_VectorAndInvariants()
    {
        var report = CompatibilityEngine.Calculate(Person("2002-11-25"), Person("1999-03-12"));
        Assert.Equal("1.0", report.Version);
        Assert.Equal("L1", report.InputSummary.Completeness);
        Assert.Equal(0.45, report.Result.ConfidenceAstro, 4);

        var matrix = report.Result.Modules.Single(m => m.Id == "matrix");
        Assert.Equal(69.4, matrix.Score, 1);
        Assert.Equal(0.306, matrix.WeightActive, 3);
        Assert.Contains(report.Result.Flags, f => f.Code == "input.incomplete");

        var json1 = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var json2 = JsonSerializer.Serialize(CompatibilityEngine.Calculate(Person("2002-11-25"), Person("1999-03-12")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(json1, json2);
        Assert.Contains("\"input_summary\"", json1);
        Assert.Contains("\"A_to_B\"", json1);
    }

    [Fact]
    public void FullReport_Symmetric()
    {
        var forward = CompatibilityEngine.Calculate(Person("2002-11-25"), Person("1999-03-12"));
        var backward = CompatibilityEngine.Calculate(Person("1999-03-12"), Person("2002-11-25"));
        Assert.Equal(forward.Result.Overall, backward.Result.Overall);
        Assert.Equal(forward.Result.Spheres, backward.Result.Spheres);
        foreach (var id in new[] { "matrix", "synastry", "composite", "pythagoras", "chinese", "numerology", "tarot", "moon_phase", "planetary_day" })
        {
            Assert.Equal(forward.Result.Modules.Single(m => m.Id == id).Score,
                backward.Result.Modules.Single(m => m.Id == id).Score, 4);
        }
    }

    [Fact]
    public void CriticalFlag_CapsOverall()
    {
        var report = CompatibilityEngine.Calculate(Person("2002-11-25"), Person("1990-01-02"));
        Assert.True(report.Result.Overall <= 72);
        Assert.Contains(report.Result.Flags, f => f.Severity == "critical" && f.Code == "matrix.tower_center");
        Assert.Contains("Башня", report.Result.Flags.First(f => f.Severity == "critical").Text);
    }

    [Fact]
    public void FullReport_L3_DavisonAndHouses()
    {
        var a = Person("2002-11-25", "14:30", "Europe/Moscow", 55.7558, 37.6173, "Анна");
        var b = Person("1999-03-12", "08:15", "Europe/Moscow", 55.7558, 37.6173, "Иван");
        var report = CompatibilityEngine.Calculate(a, b);
        Assert.Equal("L3", report.InputSummary.Completeness);
        Assert.Equal(1.0, report.Result.ConfidenceAstro, 4);
        var synastry = report.Result.Modules.Single(m => m.Id == "synastry");
        Assert.Equal(true, synastry.Details["overlays_used"]);
        Assert.NotNull(synastry.Asymmetry);
        var composite = report.Result.Modules.Single(m => m.Id == "composite");
        Assert.Equal("davison", composite.Details["method"]);
        Assert.NotNull(composite.Details["positions"]);

        var swapped = CompatibilityEngine.Calculate(b, a);
        Assert.Equal(report.Result.Overall, swapped.Result.Overall);
        Assert.Equal(report.Result.Spheres, swapped.Result.Spheres);
    }

    [Theory]
    [InlineData("2002-02-30", null, null, "bad_date")]
    [InlineData("1899-12-31", null, null, "old_date")]
    [InlineData("2002-11-25", "25:00", "Europe/Moscow", "bad_time")]
    [InlineData("2002-11-25", "12:00", null, "time_without_tz")]
    [InlineData("2002-11-25", null, "Mars/Olympus", "bad_tz")]
    public void InvalidInput_ReturnsValidationError(string date, string? time, string? tz, string _)
    {
        var ex = Assert.Throws<CompatibilityException>(() =>
            CompatibilityEngine.Calculate(Person(date, time, tz), Person("1999-03-12")));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public void PlaceWithoutTimezone_ReturnsValidationError()
    {
        var ex = Assert.Throws<CompatibilityException>(() =>
            CompatibilityEngine.Calculate(Person("2002-11-25", null, null, 55.7, 37.6), Person("1999-03-12")));
        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public void UnknownTime_IsDegradedAndMoonCanBeExcluded()
    {
        var person = PersonData.Parse(Person("2002-11-25", "12:00", "Europe/Moscow", accuracy: "unknown"), "a");
        Assert.False(person.HasTime);
        Assert.Equal(1, person.CompletenessLevel);
        Assert.Equal(0.45, person.AstroConfidence().Synastry);
    }
}
