namespace Compatibility.Application;

internal static class MoonPhaseModule
{
    public const double SynodicMonth = 29.530588853;
    public const double ReferenceNewMoon = 2451550.1;

    public static double MoonAge(double jd)
    {
        var age = (jd - ReferenceNewMoon) % SynodicMonth;
        return age < 0 ? age + SynodicMonth : age;
    }

    public static int PhaseIndex(double jd)
    {
        var age = MoonAge(jd);
        return (int)Math.Round(age / SynodicMonth * 8, MidpointRounding.AwayFromZero) % 8;
    }

    public static int PhaseScore(int a, int b)
    {
        var diff = Math.Abs(a - b);
        var d = Math.Min(diff, 8 - diff);
        return CompatibilityTables.MoonPhaseScores[d];
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var jdA = AstroMath.BirthJd(personA);
        var jdB = AstroMath.BirthJd(personB);
        var phaseA = PhaseIndex(jdA);
        var phaseB = PhaseIndex(jdB);
        var score = PhaseScore(phaseA, phaseB);
        var nameA = CompatibilityTables.MoonPhases[phaseA];
        var nameB = CompatibilityTables.MoonPhases[phaseB];
        var confidence = personA.HasTime && personB.HasTime ? 1.0 : 0.8;
        var details = new Dictionary<string, object?>
        {
            ["phase_a"] = new Dictionary<string, object?>
                { ["index"] = phaseA, ["name"] = nameA, ["age_days"] = CompatibilityMath.Round4(MoonAge(jdA)) },
            ["phase_b"] = new Dictionary<string, object?>
                { ["index"] = phaseB, ["name"] = nameB, ["age_days"] = CompatibilityMath.Round4(MoonAge(jdB)) }
        };
        return new ModuleResult("moon_phase", score, confidence,
            $"Фазы Луны: {nameA} и {nameB}.", details, []);
    }
}

internal static class PlanetaryDayModule
{
    public static string PlanetForDate(DateOnly date) => CompatibilityTables.WeekdayPlanets[(int)date.DayOfWeek];

    public static int ScoreForPlanets(string planetA, string planetB) =>
        CompatibilityTables.PlanetaryDayTable[
            CompatibilityTables.PlanetaryDayScores[planetA],
            CompatibilityTables.PlanetaryDayScores[planetB]];

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var planetA = PlanetForDate(personA.BirthDate);
        var planetB = PlanetForDate(personB.BirthDate);
        var score = ScoreForPlanets(planetA, planetB);
        var details = new Dictionary<string, object?>
        {
            ["planet_a"] = planetA,
            ["planet_b"] = planetB,
            ["weekday_a"] = personA.BirthDate.DayOfWeek.ToString(),
            ["weekday_b"] = personB.BirthDate.DayOfWeek.ToString()
        };
        return new ModuleResult("planetary_day", score, 1.0,
            $"Планетарные дни: {planetA} и {planetB}.", details, []);
    }
}
