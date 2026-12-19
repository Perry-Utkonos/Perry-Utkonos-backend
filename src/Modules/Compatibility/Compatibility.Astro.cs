using Compatibility.Contracts;

namespace Compatibility.Application;

internal sealed record AspectHit(CompatibilityTables.AspectDef Aspect, double Error, double Strength, double Delta);

internal sealed class NatalChart
{
    public required double Jd { get; init; }
    public required Dictionary<string, double> Planets { get; init; }
    public double? Asc { get; init; }
    public double? Mc { get; init; }
    public double[]? Cusps { get; init; }
    public string HouseSystem { get; init; } = "none";
    public bool MoonUnstable { get; init; }

    public bool AnglesAvailable => Asc.HasValue && Mc.HasValue && Cusps is not null;

    public Dictionary<string, double> Bodies()
    {
        var bodies = new Dictionary<string, double>(Planets, StringComparer.Ordinal);
        if (Asc is { } asc) bodies["Asc"] = asc;
        if (Mc is { } mc) bodies["MC"] = mc;
        return bodies;
    }
}

internal static class AstroMath
{
    private const double DegToRad = Math.PI / 180.0;

    public static double Jd(DateTime utc) => utc.ToOADate() + 2415018.5;

    public static DateTime LocalToUtc(DateTime local, TimeZoneInfo? tz, string label, bool strict = true)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (tz is null) return DateTime.SpecifyKind(local, DateTimeKind.Utc);
        if (tz.IsInvalidTime(local))
        {
            if (strict)
                throw new CompatibilityException(400,
                    $"{label}.birth_time: такого местного времени нет в часовом поясе {tz.Id} (переход на летнее время).");
            // для проверки стабильности луны просто сдвигаемся на час вперёд
            for (var i = 0; i < 4; i++)
            {
                local = local.AddHours(1);
                if (!tz.IsInvalidTime(local)) break;
            }
        }
        try { return TimeZoneInfo.ConvertTimeToUtc(local, tz); }
        catch (ArgumentException)
        {
            throw new CompatibilityException(400, $"{label}.birth_time: время не удалось перевести в UTC для {tz.Id}.");
        }
    }

    public static double BirthJd(PersonData person)
    {
        DateTime utc;
        if (person.HasTime && person.BirthTime is { } time)
        {
            utc = LocalToUtc(person.BirthDate.ToDateTime(time), person.TimeZone, person.Label);
        }
        else
        {
            // без времени считаем на полдень, как в тз
            var noon = person.BirthDate.ToDateTime(new TimeOnly(12, 0));
            utc = LocalToUtc(noon, person.TimeZone, person.Label, strict: false);
        }
        return Jd(utc);
    }

    public static NatalChart BuildChart(PersonData person)
    {
        var jd = BirthJd(person);
        var planets = AstroMath.Planets(jd);
        var moonUnstable = false;

        if (!person.HasTime)
        {
            var startLocal = person.BirthDate.ToDateTime(new TimeOnly(0, 0));
            var endLocal = person.BirthDate.ToDateTime(new TimeOnly(23, 59));
            var jdStart = Jd(LocalToUtc(startLocal, person.TimeZone, person.Label, strict: false));
            var jdEnd = Jd(LocalToUtc(endLocal, person.TimeZone, person.Label, strict: false));
            var signStart = AstroMath.SignIndex(AstroMath.MoonLongitude(jdStart));
            var signEnd = AstroMath.SignIndex(AstroMath.MoonLongitude(jdEnd));
            if (signStart != signEnd)
            {
                planets.Remove("Moon");
                moonUnstable = true;
            }
        }

        double? asc = null, mc = null;
        double[]? cusps = null;
        var houseSystem = "none";
        if (person.ExactTime && person.Place is { } place)
        {
            var angles = AstroMath.Angles(jd, place.Lat, place.Lon);
            asc = angles.Asc;
            mc = angles.Mc;
            cusps = angles.Cusps;
            houseSystem = angles.HouseSystem;
        }

        return new NatalChart
        {
            Jd = jd,
            Planets = planets,
            Asc = asc,
            Mc = mc,
            Cusps = cusps,
            HouseSystem = houseSystem,
            MoonUnstable = moonUnstable
        };
    }

    public static NatalChart BuildChartAtJd(double jd, double lat, double lon)
    {
        var angles = Angles(jd, lat, lon);
        return new NatalChart
        {
            Jd = jd,
            Planets = Planets(jd),
            Asc = angles.Asc,
            Mc = angles.Mc,
            Cusps = angles.Cusps,
            HouseSystem = angles.HouseSystem
        };
    }

    public static int SignIndex(double lon) => (int)Math.Floor(CompatibilityMath.Norm360(lon) / 30.0) % 12;

    public static double MoonLongitude(double jd)
    {
        var d = jd - 2451543.5;
        var sun = Sun(d);
        var N = CompatibilityMath.Norm360(125.1228 - 0.0529538083 * d);
        var incl = 5.1454;
        var w = 318.0634 + 0.1643573223 * d;
        var a = 60.2666;
        var e = 0.054900;
        var M = CompatibilityMath.Norm360(115.3654 + 13.0649929509 * d);
        var E = SolveKepler(M, e);
        var xv = a * (Math.Cos(E) - e);
        var yv = a * Math.Sqrt(1 - e * e) * Math.Sin(E);
        var v = CompatibilityMath.Deg(Math.Atan2(yv, xv));
        var r = Math.Sqrt(xv * xv + yv * yv);
        var xh = r * (CosD(N) * CosD(v + w) - SinD(N) * SinD(v + w) * CosD(incl));
        var yh = r * (SinD(N) * CosD(v + w) + CosD(N) * SinD(v + w) * CosD(incl));
        var lon = CompatibilityMath.Norm360(CompatibilityMath.Deg(Math.Atan2(yh, xh)));

        var Lm = CompatibilityMath.Norm360(N + w + M);
        var D = CompatibilityMath.Norm360(Lm - sun.MeanLongitude);
        var F = CompatibilityMath.Norm360(Lm - N);
        var Mm = M;
        var Ms = sun.MeanAnomaly;

        lon += -1.274 * SinD(Mm - 2 * D)
               + 0.658 * SinD(2 * D)
               - 0.186 * SinD(Ms)
               - 0.059 * SinD(2 * Mm - 2 * D)
               - 0.057 * SinD(Mm - 2 * D + Ms)
               + 0.053 * SinD(Mm + 2 * D)
               + 0.046 * SinD(2 * D - Ms)
               + 0.041 * SinD(Mm - Ms)
               - 0.035 * SinD(D)
               - 0.031 * SinD(Mm + Ms)
               - 0.015 * SinD(2 * F - 2 * D)
               + 0.011 * SinD(Mm - 4 * D);
        return CompatibilityMath.Norm360(lon);
    }

    public static Dictionary<string, double> Planets(double jd)
    {
        var d = jd - 2451543.5;
        var sun = Sun(d);
        var result = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["Sun"] = sun.Longitude,
            ["Moon"] = MoonLongitude(jd)
        };
        foreach (var body in new[] { "Mercury", "Venus", "Mars", "Jupiter", "Saturn", "Uranus", "Neptune", "Pluto" })
            result[body] = PlanetLongitude(body, d, sun);
        return result;
    }

    private sealed record SunData(double X, double Y, double Longitude, double MeanAnomaly, double MeanLongitude);

    private static SunData Sun(double d)
    {
        var w = 282.9404 + 4.70935E-5 * d;
        var e = 0.016709 - 1.151E-9 * d;
        var M = CompatibilityMath.Norm360(356.0470 + 0.9856002585 * d);
        var E = M + CompatibilityMath.Deg(e * SinD(M) * (1 + e * CosD(M)));
        var xv = CosD(E) - e;
        var yv = Math.Sqrt(1 - e * e) * SinD(E);
        var v = CompatibilityMath.Deg(Math.Atan2(yv, xv));
        var r = Math.Sqrt(xv * xv + yv * yv);
        var lon = CompatibilityMath.Norm360(v + w);
        return new SunData(r * CosD(lon), r * SinD(lon), lon, M, CompatibilityMath.Norm360(M + w));
    }

    private static double PlanetLongitude(string body, double d, SunData sun)
    {
        var (N, incl, w, a, e, M) = Elements(body, d);
        var E = SolveKepler(M, e);
        var xv = a * (Math.Cos(E) - e);
        var yv = a * Math.Sqrt(1 - e * e) * Math.Sin(E);
        var v = CompatibilityMath.Deg(Math.Atan2(yv, xv));
        var r = Math.Sqrt(xv * xv + yv * yv);
        var xh = r * (CosD(N) * CosD(v + w) - SinD(N) * SinD(v + w) * CosD(incl));
        var yh = r * (SinD(N) * CosD(v + w) + CosD(N) * SinD(v + w) * CosD(incl));
        var zh = r * (SinD(v + w) * SinD(incl));

        if (body is "Jupiter" or "Saturn" or "Uranus")
        {
            var latH = CompatibilityMath.Deg(Math.Atan2(zh, Math.Sqrt(xh * xh + yh * yh)));
            var lonH = CompatibilityMath.Deg(Math.Atan2(yh, xh));
            var Mj = CompatibilityMath.Norm360(Elements("Jupiter", d).M);
            var Ms = CompatibilityMath.Norm360(Elements("Saturn", d).M);
            var Mu = CompatibilityMath.Norm360(Elements("Uranus", d).M);
            var dlon = body switch
            {
                "Jupiter" => -0.332 * SinD(2 * Mj - 5 * Ms - 67.6) - 0.056 * SinD(2 * Mj - 2 * Ms + 21)
                             + 0.042 * SinD(3 * Mj - 5 * Ms + 21) - 0.036 * SinD(Mj - 2 * Ms)
                             + 0.022 * CosD(Mj - Ms) + 0.023 * SinD(2 * Mj - 3 * Ms + 52)
                             - 0.016 * SinD(Mj - 5 * Ms - 69),
                "Saturn" => 0.812 * SinD(2 * Mj - 5 * Ms - 67.6) - 0.229 * CosD(2 * Mj - 4 * Ms - 2)
                            + 0.119 * SinD(Mj - 2 * Ms - 3) + 0.046 * SinD(2 * Mj - 6 * Ms - 69)
                            + 0.014 * SinD(Mj - 3 * Ms + 32),
                _ => 0.040 * SinD(Ms - 2 * Mu + 6) + 0.035 * SinD(Ms - 3 * Mu + 33)
                     + 0.015 * SinD(Mj - Mu + 20)
            };
            lonH += dlon;
            xh = r * CosD(lonH) * CosD(latH);
            yh = r * SinD(lonH) * CosD(latH);
        }

        var xg = xh + sun.X;
        var yg = yh + sun.Y;
        return CompatibilityMath.Norm360(CompatibilityMath.Deg(Math.Atan2(yg, xg)));
    }

    private static (double N, double i, double w, double a, double e, double M) Elements(string body, double d) => body switch
    {
        "Mercury" => (48.3313 + 3.24587E-5 * d, 7.0047 + 5.00E-8 * d, 29.1241 + 1.01444E-5 * d,
            0.387098, 0.205635 + 5.59E-10 * d, 168.6562 + 4.0923344368 * d),
        "Venus" => (76.6799 + 2.46590E-5 * d, 3.3946 + 2.75E-8 * d, 54.8910 + 1.38374E-5 * d,
            0.723330, 0.006773 - 1.302E-9 * d, 48.0052 + 1.6021302244 * d),
        "Mars" => (49.5574 + 2.11081E-5 * d, 1.8497 - 1.78E-8 * d, 286.5016 + 2.92961E-5 * d,
            1.523688, 0.093405 + 2.516E-9 * d, 18.6021 + 0.5240207766 * d),
        "Jupiter" => (100.4542 + 2.76854E-5 * d, 1.3030 - 1.557E-7 * d, 273.8777 + 1.64505E-5 * d,
            5.20256, 0.048498 + 4.469E-9 * d, 19.8950 + 0.0830853001 * d),
        "Saturn" => (113.6634 + 2.38980E-5 * d, 2.4886 - 1.081E-7 * d, 339.3939 + 2.97661E-5 * d,
            9.55475, 0.055546 - 9.499E-9 * d, 316.9670 + 0.0334442282 * d),
        "Uranus" => (74.0005 + 1.3978E-5 * d, 0.7733 + 1.9E-8 * d, 96.6612 + 3.0565E-5 * d,
            19.18171 - 1.55E-8 * d, 0.047318 + 7.45E-9 * d, 142.5905 + 0.011725806 * d),
        "Neptune" => (131.7806 + 3.0173E-5 * d, 1.7700 - 2.55E-7 * d, 272.8461 - 6.027E-6 * d,
            30.05826 + 3.313E-8 * d, 0.008606 + 2.15E-9 * d, 260.2471 + 0.005995147 * d),
        "Pluto" => (110.30347, 17.14175, 113.76329, 39.48168677, 0.24880766, 14.53 + 0.0039757 * d),
        _ => throw new ArgumentOutOfRangeException(nameof(body))
    };

    private static double SolveKepler(double meanAnomalyDeg, double e)
    {
        var m = CompatibilityMath.Rad(CompatibilityMath.Norm360(meanAnomalyDeg));
        var E = m + e * Math.Sin(m) * (1 + e * Math.Cos(m));
        for (var i = 0; i < 12; i++)
        {
            var dE = (E - e * Math.Sin(E) - m) / (1 - e * Math.Cos(E));
            E -= dE;
            if (Math.Abs(dE) < 1e-11) break;
        }
        return E;
    }

    public sealed record AngleResult(double Asc, double Mc, double[] Cusps, string HouseSystem);

    public static AngleResult Angles(double jd, double lat, double lon)
    {
        var t = (jd - 2451545.0) / 36525.0;
        var eps = 23.4392911 - 0.0130042 * t;
        var gmst = 280.46061837 + 360.98564736629 * (jd - 2451545.0)
                                            + 0.000387933 * t * t - t * t * t / 38710000.0;
        var ramc = CompatibilityMath.Norm360(gmst + lon);
        var mc = CompatibilityMath.Norm360(CompatibilityMath.Deg(
            Math.Atan2(SinD(ramc), CosD(ramc) * CosD(eps))));
        var asc = CompatibilityMath.Norm360(CompatibilityMath.Deg(
            Math.Atan2(CosD(ramc), -(SinD(ramc) * CosD(eps) + TanD(lat) * SinD(eps)))));

        var cusps = new double[13];
        var equal = Math.Abs(lat) >= 66.5;
        if (!equal)
        {
            double? Cusp(int house)
            {
                var ra = ramc + house switch { 11 => 30, 12 => 60, 2 => 120, _ => 150 };
                for (var iter = 0; iter < 60; iter++)
                {
                    var cuspLon = CompatibilityMath.Norm360(CompatibilityMath.Deg(
                        Math.Atan2(SinD(ra), CosD(ra) * CosD(eps))));
                    var dec = CompatibilityMath.Deg(Math.Asin(CompatibilityMath.Clamp(SinD(eps) * SinD(cuspLon), -1, 1)));
                    var x = Math.Tan(CompatibilityMath.Rad(lat)) * Math.Tan(CompatibilityMath.Rad(dec));
                    if (Math.Abs(x) >= 0.999999) return null;
                    var ad = CompatibilityMath.Deg(Math.Asin(x));
                    var offset = house switch
                    {
                        11 => 30 + ad / 3,
                        12 => 60 + 2 * ad / 3,
                        2 => 120 - ad / 3,
                        _ => 150 - 2 * ad / 3
                    };
                    var next = ramc + offset;
                    if (Math.Abs(CompatibilityMath.Norm180(next - ra)) < 1e-8)
                        return cuspLon;
                    ra = next;
                }
                return CompatibilityMath.Norm360(CompatibilityMath.Deg(
                    Math.Atan2(SinD(ra), CosD(ra) * CosD(eps))));
            }

            var c11 = Cusp(11);
            var c12 = Cusp(12);
            var c2 = Cusp(2);
            var c3 = Cusp(3);
            if (c11 is null || c12 is null || c2 is null || c3 is null)
            {
                equal = true;
            }
            else
            {
                cusps[1] = asc;
                cusps[2] = c2.Value;
                cusps[3] = c3.Value;
                cusps[4] = CompatibilityMath.Norm360(mc + 180);
                cusps[5] = CompatibilityMath.Norm360(c11.Value + 180);
                cusps[6] = CompatibilityMath.Norm360(c12.Value + 180);
                cusps[7] = CompatibilityMath.Norm360(asc + 180);
                cusps[8] = CompatibilityMath.Norm360(c2.Value + 180);
                cusps[9] = CompatibilityMath.Norm360(c3.Value + 180);
                cusps[10] = mc;
                cusps[11] = c11.Value;
                cusps[12] = c12.Value;
            }
        }
        if (equal)
        {
            for (var i = 1; i <= 12; i++)
                cusps[i] = CompatibilityMath.Norm360(asc + 30 * (i - 1));
        }
        return new AngleResult(asc, mc, cusps, equal ? "equal" : "placidus");
    }

    public static int HouseOf(double longitude, double[] cusps)
    {
        for (var i = 1; i <= 12; i++)
        {
            var start = cusps[i];
            var end = cusps[i == 12 ? 1 : i + 1];
            var span = CompatibilityMath.Norm360(end - start);
            if (CompatibilityMath.Norm360(longitude - start) < span) return i;
        }
        return 1;
    }

    public static AspectHit? FindAspect(double lonA, double lonB, string bodyA, string bodyB)
    {
        var delta = Math.Abs(CompatibilityMath.Norm180(lonA - lonB));
        var luminary = bodyA is "Sun" or "Moon" || bodyB is "Sun" or "Moon";
        AspectHit? best = null;
        foreach (var aspect in CompatibilityTables.Aspects)
        {
            var orb = luminary ? aspect.LuminaryOrb : aspect.Orb;
            var error = Math.Abs(delta - aspect.Angle);
            if (error > orb + 1e-9) continue;
            if (best is null || error < best.Error - 1e-9 ||
                (Math.Abs(error - best.Error) <= 1e-9 && aspect.Priority > best.Aspect.Priority))
            {
                var strength = error >= orb - 1e-9 ? 0 : CompatibilityMath.Clamp(1 - error / orb, 0, 1);
                best = new AspectHit(aspect, error, strength, delta);
            }
        }
        return best;
    }

    public static double Tone(AspectHit hit, int sphere, string bodyA, string bodyB)
    {
        var value = sphere == 0
            ? (CompatibilityTables.ChemicalPairs.Contains(CompatibilityTables.PairKey(bodyA, bodyB))
                ? hit.Aspect.ToneAChemical
                : hit.Aspect.ToneANormal)
            : hit.Aspect.ToneE;
        var pairKey = CompatibilityTables.PairKey(bodyA, bodyB);
        foreach (var o in CompatibilityTables.SynastryOverrides)
        {
            if (o.Pair == pairKey && o.Aspect == hit.Aspect.Name && o.Sphere == sphere)
                value = o.Value;
        }
        return value;
    }

    private static double SinD(double deg) => Math.Sin(deg * DegToRad);
    private static double CosD(double deg) => Math.Cos(deg * DegToRad);
    private static double TanD(double deg) => Math.Tan(deg * DegToRad);
}
