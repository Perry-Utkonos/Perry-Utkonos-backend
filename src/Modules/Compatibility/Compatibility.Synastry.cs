using Compatibility.Contracts;

namespace Compatibility.Application;

internal sealed record SynastryContact(string BodyA, string BodyB, AspectHit Hit, double PairWeight);

internal static class SynastryModule
{
    private static readonly Dictionary<string, string> BodyNames = new()
    {
        ["Sun"] = "Солнце", ["Moon"] = "Луна", ["Mercury"] = "Меркурий", ["Venus"] = "Венера",
        ["Mars"] = "Марс", ["Jupiter"] = "Юпитер", ["Saturn"] = "Сатурн", ["Uranus"] = "Уран",
        ["Neptune"] = "Нептун", ["Pluto"] = "Плутон", ["Asc"] = "Асцендент", ["MC"] = "MC"
    };

    private static bool IsHarmonic(AspectHit hit) => hit.Aspect.Name is "trine" or "sextile";

    private static bool IsHard(AspectHit hit) => hit.Aspect.Name is "square" or "opposition";

    private static bool IsHardNear(AspectHit hit, double maxError) => IsHard(hit) && hit.Error <= maxError + 1e-9;

    private static readonly Dictionary<string, string> BodyDative = new()
    {
        ["Sun"] = "Солнцу", ["Moon"] = "Луне", ["Mercury"] = "Меркурию", ["Venus"] = "Венере",
        ["Mars"] = "Марсу", ["Jupiter"] = "Юпитеру", ["Saturn"] = "Сатурну", ["Uranus"] = "Урану",
        ["Neptune"] = "Нептуну", ["Pluto"] = "Плутону", ["Asc"] = "Асценденту", ["MC"] = "MC"
    };

    private static readonly Dictionary<string, string> BodyInstrumental = new()
    {
        ["Sun"] = "Солнцем", ["Moon"] = "Луной", ["Mercury"] = "Меркурием", ["Venus"] = "Венерой",
        ["Mars"] = "Марсом", ["Jupiter"] = "Юпитером", ["Saturn"] = "Сатурном", ["Uranus"] = "Ураном",
        ["Neptune"] = "Нептуном", ["Pluto"] = "Плутоном", ["Asc"] = "Асцендентом", ["MC"] = "MC"
    };

    private static string ContactText(SynastryContact contact)
    {
        var a = BodyNames.GetValueOrDefault(contact.BodyA, contact.BodyA);
        var b = BodyNames.GetValueOrDefault(contact.BodyB, contact.BodyB);
        var tone = contact.Hit.Aspect.Name switch
        {
            "trine" => "поддержка и лёгкий контакт",
            "sextile" => "мягкое сближение",
            "conjunction" => "сильное сближение",
            "square" => "зона напряжения",
            _ => "зона притяжения и напряжения"
        };
        if (CompatibilityTables.PairKey(contact.BodyA, contact.BodyB) == CompatibilityTables.PairKey("Venus", "Mars"))
            tone = "сильное влечение";
        var phrase = contact.Hit.Aspect.Name switch
        {
            "trine" => $"в трине к {BodyDative.GetValueOrDefault(contact.BodyB, b)}",
            "sextile" => $"в секстиле к {BodyDative.GetValueOrDefault(contact.BodyB, b)}",
            "square" => $"в квадрате к {BodyDative.GetValueOrDefault(contact.BodyB, b)}",
            "opposition" => $"в оппозиции к {BodyDative.GetValueOrDefault(contact.BodyB, b)}",
            _ => $"в соединении с {BodyInstrumental.GetValueOrDefault(contact.BodyB, b)}"
        };
        return $"{a} A {phrase} B, орб {contact.Hit.Error:0.0}° — {tone}";
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB, NatalChart chartA, NatalChart chartB)
    {
        var bodiesA = CompatibilityTables.NatalBodyWeights
            .Where(x => chartA.Bodies().ContainsKey(x.Name)).Select(x => x.Name).ToArray();
        var bodiesB = CompatibilityTables.NatalBodyWeights
            .Where(x => chartB.Bodies().ContainsKey(x.Name)).Select(x => x.Name).ToArray();

        var contacts = new List<SynastryContact>();
        var raw = new double[4];
        var possible = new double[4];
        var chartBodiesA = chartA.Bodies();
        var chartBodiesB = chartB.Bodies();

        foreach (var bodyA in bodiesA)
        {
            foreach (var bodyB in bodiesB)
            {
                var hit = AstroMath.FindAspect(chartBodiesA[bodyA], chartBodiesB[bodyB], bodyA, bodyB);
                if (hit is null) continue;
                var pair = CompatibilityTables.Pair(bodyA, bodyB);
                var contact = new SynastryContact(bodyA, bodyB, hit, pair.Weight);
                contacts.Add(contact);
                for (var s = 0; s < 4; s++)
                {
                    var tone = AstroMath.Tone(hit, s, bodyA, bodyB);
                    raw[s] += pair.Weight * pair.Affinity[s] * tone * hit.Strength;
                    possible[s] += pair.Weight * pair.Affinity[s] * 4.5;
                }
            }
        }

        var baseSpheres = new double[4];
        for (var s = 0; s < 4; s++)
            baseSpheres[s] = possible[s] > 0
                ? CompatibilityMath.Clamp(50 + 60 * raw[s] / possible[s], 0, 100)
                : 50;

        var spheres = (double[])baseSpheres.Clone();
        double[]? overlayAB = null;
        double[]? overlayBA = null;
        var notesAB = new List<string>();
        var notesBA = new List<string>();

        if (chartA.AnglesAvailable && chartB.AnglesAvailable)
        {
            overlayAB = Overlay(chartA, chartB, personA.Who, personB.Who, notesAB);
            overlayBA = Overlay(chartB, chartA, personB.Who, personA.Who, notesBA);
            for (var s = 0; s < 4; s++)
            {
                var total = CompatibilityMath.Clamp(overlayAB[s] + overlayBA[s], -5, 5);
                spheres[s] = CompatibilityMath.Clamp(baseSpheres[s] + total, 0, 100);
            }
        }

        var score = 0.30 * spheres[0] + 0.30 * spheres[1] + 0.20 * spheres[2] + 0.20 * spheres[3];
        var flags = new List<CompatibilityFlagDto>();

        var saturnHard = contacts.Where(c => IsHardNear(c.Hit, 3) &&
            (c.BodyA == "Saturn" && c.BodyB is "Sun" or "Moon" or "Venus" ||
             c.BodyB == "Saturn" && c.BodyA is "Sun" or "Moon" or "Venus")).ToArray();
        var moonSaturnHardNear = contacts.Any(c => IsHardNear(c.Hit, 1.5) &&
            CompatibilityTables.PairKey(c.BodyA, c.BodyB) == CompatibilityTables.PairKey("Moon", "Saturn"));

        if (saturnHard.Length >= 2 || moonSaturnHardNear)
            flags.Add(new("critical", "synastry.saturn_pressure",
                "Выраженное эмоциональное сдерживание или давление"));
        else if (saturnHard.Length >= 1)
            flags.Add(new("warning", "synastry.saturn_hard", "Сатурн: тема холода, долга или давления"));

        var marsFriction = contacts.Any(c => IsHardNear(c.Hit, 2) &&
            (CompatibilityTables.PairKey(c.BodyA, c.BodyB) == CompatibilityTables.PairKey("Mars", "Mars") ||
             CompatibilityTables.PairKey(c.BodyA, c.BodyB) == CompatibilityTables.PairKey("Mars", "Saturn")));
        if (marsFriction)
            flags.Add(new("warning", "synastry.mars_friction",
                "Конкуренция или трение воли: нужны правила конфликта"));

        var hasSupport = contacts.Any(c => c.PairWeight >= 1.5 && IsHarmonic(c.Hit) && c.Hit.Strength > 0);
        if (!hasSupport)
            flags.Add(new("warning", "synastry.low_support", "Мало естественной поддержки"));

        var topContacts = contacts
            .Where(c => c.Hit.Strength > 0)
            .OrderByDescending(c => c.PairWeight * c.Hit.Strength)
            .ThenBy(c => c.Hit.Error)
            .ThenBy(c => c.BodyA, StringComparer.Ordinal)
            .ThenBy(c => c.BodyB, StringComparer.Ordinal)
            .Take(5)
            .Select(c => new Dictionary<string, object?>
            {
                ["body_a"] = c.BodyA,
                ["body_b"] = c.BodyB,
                ["aspect"] = c.Hit.Aspect.Name,
                ["aspect_ru"] = c.Hit.Aspect.Ru,
                ["orb"] = CompatibilityMath.Round1(c.Hit.Error),
                ["strength"] = CompatibilityMath.Round4(c.Hit.Strength),
                ["text"] = ContactText(c)
            }).ToList();

        CompatibilityAsymmetryDto? asymmetry = null;
        if (overlayAB is not null && overlayBA is not null)
        {
            var deltaAB = overlayAB.Sum();
            var deltaBA = overlayBA.Sum();
            asymmetry = new CompatibilityAsymmetryDto(
                new CompatibilityDirectedDto(
                    CompatibilityMath.Round1(CompatibilityMath.Clamp(score + deltaAB / 4.0, 0, 100)), notesAB.ToArray()),
                new CompatibilityDirectedDto(
                    CompatibilityMath.Round1(CompatibilityMath.Clamp(score + deltaBA / 4.0, 0, 100)), notesBA.ToArray()));
        }

        var details = new Dictionary<string, object?>
        {
            ["spheres"] = new Dictionary<string, object?>
            {
                ["attraction"] = CompatibilityMath.Round1(spheres[0]),
                ["emotions"] = CompatibilityMath.Round1(spheres[1]),
                ["household"] = CompatibilityMath.Round1(spheres[2]),
                ["growth"] = CompatibilityMath.Round1(spheres[3])
            },
            ["base_spheres"] = new Dictionary<string, object?>
            {
                ["attraction"] = CompatibilityMath.Round1(baseSpheres[0]),
                ["emotions"] = CompatibilityMath.Round1(baseSpheres[1]),
                ["household"] = CompatibilityMath.Round1(baseSpheres[2]),
                ["growth"] = CompatibilityMath.Round1(baseSpheres[3])
            },
            ["contacts_count"] = contacts.Count,
            ["top_contacts"] = topContacts,
            ["planets_a"] = RoundPositions(chartA.Planets),
            ["planets_b"] = RoundPositions(chartB.Planets),
            ["moon_excluded_a"] = chartA.MoonUnstable,
            ["moon_excluded_b"] = chartB.MoonUnstable,
            ["angles_a"] = chartA.AnglesAvailable,
            ["angles_b"] = chartB.AnglesAvailable,
            ["house_system_a"] = chartA.HouseSystem,
            ["house_system_b"] = chartB.HouseSystem,
            ["overlays_used"] = overlayAB is not null
        };
        if (overlayAB is not null && overlayBA is not null)
        {
            details["overlay_a_to_b"] = overlayAB.Select(CompatibilityMath.Round1).ToArray();
            details["overlay_b_to_a"] = overlayBA.Select(CompatibilityMath.Round1).ToArray();
        }

        var summary = contacts.Count == 0
            ? "Значимых аспектов между картами не найдено."
            : $"Найдено контактов: {contacts.Count}. {topContacts.FirstOrDefault()?["text"]}";
        var highlights = topContacts.Take(3).Select(c => (string)c["text"]!).ToArray();

        return new ModuleResult(
            "synastry",
            CompatibilityMath.Round1(score),
            ConfidenceFor(personA, personB).Synastry,
            summary,
            details,
            flags.ToArray(),
            asymmetry,
            highlights);
    }

    private static (double Synastry, double Composite) ConfidenceFor(PersonData a, PersonData b) =>
        (Math.Min(a.AstroConfidence().Synastry, b.AstroConfidence().Synastry),
         Math.Min(a.AstroConfidence().Composite, b.AstroConfidence().Composite));

    private static Dictionary<string, double> RoundPositions(Dictionary<string, double> planets) =>
        planets.ToDictionary(kv => kv.Key, kv => CompatibilityMath.Round1(kv.Value), StringComparer.Ordinal);

    public static double[] Overlay(NatalChart source, NatalChart houses, string sourceLabel, string targetLabel,
        List<string> notes)
    {
        var result = new double[4];
        if (houses.Cusps is null) return result;
        foreach (var (body, longitude) in source.Planets)
        {
            if (body is "Uranus" or "Neptune" or "Pluto") continue;
            var house = AstroMath.HouseOf(longitude, houses.Cusps);
            foreach (var rule in CompatibilityTables.OverlayRules)
            {
                if (rule.Body != body || !rule.Houses.Contains(house)) continue;
                result[rule.Sphere] += rule.Value;
                notes.Add($"{BodyNames[body]} {sourceLabel} в {house}-м доме {targetLabel}: {rule.Note}");
            }
        }
        return result;
    }
}

internal static class CompositeModule
{
    public static double Midpoint(double lonA, double lonB)
    {
        var d = CompatibilityMath.Norm180(lonB - lonA);
        if (Math.Abs(Math.Abs(d) - 180) < 1e-9)
            return CompatibilityMath.Norm360(lonA + 90);
        return CompatibilityMath.Norm360(lonA + d / 2.0);
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB, NatalChart chartA, NatalChart chartB)
    {
        var davison = personA.ExactTime && personA.HasPlace && personB.ExactTime && personB.HasPlace;
        string method;
        NatalChart chart;
        Dictionary<string, double> positions;
        bool methodAngles;

        if (davison)
        {
            method = "davison";
            var jdMid = (chartA.Jd + chartB.Jd) / 2.0;
            var latMid = (personA.Place!.Lat + personB.Place!.Lat) / 2.0;
            var lonMid = Midpoint(personA.Place.Lon, personB.Place.Lon);
            chart = AstroMath.BuildChartAtJd(jdMid, latMid, lonMid);
            positions = new Dictionary<string, double>(chart.Planets, StringComparer.Ordinal);
            if (chart.Asc is { } asc) positions["Asc"] = asc;
            if (chart.Mc is { } mc) positions["MC"] = mc;
            methodAngles = chart.AnglesAvailable;
        }
        else
        {
            method = "composite";
            positions = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var body in new[] { "Sun", "Moon", "Mercury", "Venus", "Mars", "Jupiter", "Saturn" })
            {
                if (body == "Moon" && (chartA.MoonUnstable || chartB.MoonUnstable)) continue;
                if (chartA.Planets.TryGetValue(body, out var lonA) && chartB.Planets.TryGetValue(body, out var lonB))
                    positions[body] = Midpoint(lonA, lonB);
            }
            if (chartA.Asc is { } ascA && chartB.Asc is { } ascB) positions["Asc"] = Midpoint(ascA, ascB);
            if (chartA.Mc is { } mcA && chartB.Mc is { } mcB) positions["MC"] = Midpoint(mcA, mcB);
            methodAngles = positions.ContainsKey("Asc") && positions.ContainsKey("MC");
            chart = new NatalChart
            {
                Jd = (chartA.Jd + chartB.Jd) / 2.0,
                Planets = positions.Where(p => p.Key is not "Asc" and not "MC").ToDictionary(k => k.Key, v => v.Value, StringComparer.Ordinal),
                Asc = positions.TryGetValue("Asc", out var asc) ? asc : null,
                Mc = positions.TryGetValue("MC", out var mc) ? mc : null
            };
        }

        var deck = CompatibilityTables.CompositeBodies.Where(positions.ContainsKey).ToArray();
        var raw = new double[4];
        var possible = new double[4];
        var hits = new List<(string BodyA, string BodyB, AspectHit Hit)>();

        for (var i = 0; i < deck.Length; i++)
        {
            for (var j = i + 1; j < deck.Length; j++)
            {
                var bodyA = deck[i];
                var bodyB = deck[j];
                var hit = AstroMath.FindAspect(positions[bodyA], positions[bodyB], bodyA, bodyB);
                if (hit is null) continue;
                hits.Add((bodyA, bodyB, hit));
                var pair = CompatibilityTables.Pair(bodyA, bodyB);
                for (var s = 0; s < 4; s++)
                {
                    var tone = AstroMath.Tone(hit, s, bodyA, bodyB);
                    raw[s] += pair.Weight * pair.Affinity[s] * tone * hit.Strength;
                    possible[s] += pair.Weight * pair.Affinity[s] * 4.5;
                }
            }
        }

        var spheres = new double[4];
        for (var s = 0; s < 4; s++)
            spheres[s] = possible[s] > 0
                ? CompatibilityMath.Clamp(50 + 60 * raw[s] / possible[s], 0, 100)
                : 50;
        var score = 0.25 * spheres[0] + 0.30 * spheres[1] + 0.25 * spheres[2] + 0.20 * spheres[3];

        var flags = new List<CompatibilityFlagDto>();
        var saturnHard = hits.Where(h => h.Hit.Aspect.Name is "square" or "opposition" && h.Hit.Error <= 3 + 1e-9 &&
            ((h.BodyA == "Saturn" && h.BodyB is "Sun" or "Moon" or "Venus") ||
             (h.BodyB == "Saturn" && h.BodyA is "Sun" or "Moon" or "Venus"))).ToArray();
        var moonSaturnNear = hits.Any(h => h.Hit.Aspect.Name is "square" or "opposition" && h.Hit.Error <= 1.5 + 1e-9 &&
            CompatibilityTables.PairKey(h.BodyA, h.BodyB) == CompatibilityTables.PairKey("Moon", "Saturn"));
        if (saturnHard.Length >= 2 || moonSaturnNear)
            flags.Add(new("critical", "composite.cold_climate",
                "Выраженный холод или сдерживание в климате пары"));
        else if (saturnHard.Length >= 1)
            flags.Add(new("warning", "composite.saturn_hard", "Давление или холод в климате союза"));

        var confidence = Math.Min(personA.AstroConfidence().Composite, personB.AstroConfidence().Composite);
        var details = new Dictionary<string, object?>
        {
            ["method"] = method,
            ["angles_used"] = methodAngles,
            ["bodies"] = deck,
            ["positions"] = positions.ToDictionary(k => k.Key, v => CompatibilityMath.Round1(v.Value), StringComparer.Ordinal),
            ["spheres"] = new Dictionary<string, object?>
            {
                ["attraction"] = CompatibilityMath.Round1(spheres[0]),
                ["emotions"] = CompatibilityMath.Round1(spheres[1]),
                ["household"] = CompatibilityMath.Round1(spheres[2]),
                ["growth"] = CompatibilityMath.Round1(spheres[3])
            },
            ["aspects_count"] = hits.Count,
            ["top_aspects"] = hits.Count == 0 ? Array.Empty<object>() : hits
                .OrderByDescending(h => h.Hit.Strength).Take(5)
                .Select(h => (object)new Dictionary<string, object?>
                {
                    ["body_a"] = h.BodyA,
                    ["body_b"] = h.BodyB,
                    ["aspect"] = h.Hit.Aspect.Name,
                    ["orb"] = CompatibilityMath.Round1(h.Hit.Error),
                    ["strength"] = CompatibilityMath.Round4(h.Hit.Strength)
                }).ToArray()
        };
        var methodRu = method == "davison" ? "Дэвисон" : "композит середин";
        return new ModuleResult(
            "composite",
            CompatibilityMath.Round1(score),
            confidence,
            $"Метод: {methodRu}. Аспектов в карте союза: {hits.Count}.",
            details,
            flags.ToArray(),
            null,
            [$"Карта союза построена методом: {methodRu}."]);
    }
}
