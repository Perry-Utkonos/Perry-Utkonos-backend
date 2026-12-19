using Auth.Contracts;

namespace Auth.Application;

public static class NatalChartCalculator
{
    private static readonly string[] Signs =
    [
        "aries", "taurus", "gemini", "cancer", "leo", "virgo",
        "libra", "scorpio", "sagittarius", "capricorn", "aquarius", "pisces"
    ];

    private const double DegToRad = Math.PI / 180.0;
    private const double RadToDeg = 180.0 / Math.PI;
    // Schlyter orbital elements use 2000 Jan 0.0 UT as the epoch.
    private static readonly DateTime OrbitalEpoch = new(1999, 12, 31, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime J2000 = new(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public static string SignFromDate(DateOnly date)
    {
        var (month, day) = (date.Month, date.Day);
        return (month, day) switch
        {
            (3, >= 21) or (4, <= 19) => "aries",
            (4, >= 20) or (5, <= 20) => "taurus",
            (5, >= 21) or (6, <= 20) => "gemini",
            (6, >= 21) or (7, <= 22) => "cancer",
            (7, >= 23) or (8, <= 22) => "leo",
            (8, >= 23) or (9, <= 22) => "virgo",
            (9, >= 23) or (10, <= 22) => "libra",
            (10, >= 23) or (11, <= 21) => "scorpio",
            (11, >= 22) or (12, <= 21) => "sagittarius",
            (12, >= 22) or (1, <= 19) => "capricorn",
            (1, >= 20) or (2, <= 18) => "aquarius",
            _ => "pisces"
        };
    }

    public static NatalChartDto Compute(DateTime birthUtc, double? latitude, double? longitude, bool approximate)
    {
        var utc = DateTime.SpecifyKind(birthUtc, DateTimeKind.Utc);
        var d = (utc - OrbitalEpoch).TotalDays;
        var sun = Normalize(SunLongitude(d));
        var moon = Normalize(MoonLongitude(d));
        var sunSign = SignOfLongitude(sun);
        var moonSign = SignOfLongitude(moon);

        string? ascendantSign = null;
        if (latitude.HasValue && longitude.HasValue)
        {
            var ascendant = Normalize(AscendantLongitude(utc, latitude.Value, longitude.Value));
            ascendantSign = SignOfLongitude(ascendant);
        }

        var planets = new[]
        {
            new PlanetPositionDto("Sun", Math.Round(sun, 2), sunSign, false),
            new PlanetPositionDto("Moon", Math.Round(moon, 2), moonSign, false)
        };

        return new NatalChartDto(sunSign, moonSign, ascendantSign, planets, utc, approximate);
    }

    private static string SignOfLongitude(double longitude)
    {
        var index = (int)(Normalize(longitude) / 30.0) % 12;
        return Signs[index];
    }

    private static double SunLongitude(double d)
    {
        var w = 282.9404 + 4.70935E-5 * d;
        var e = 0.016709 - 1.151E-9 * d;
        var m = Normalize(356.0470 + 0.9856002585 * d);
        var mRad = m * DegToRad;
        var eccAnomaly = m + e * RadToDeg * Math.Sin(mRad) * (1 + e * Math.Cos(mRad));
        var eRad = eccAnomaly * DegToRad;
        var xv = Math.Cos(eRad) - e;
        var yv = Math.Sqrt(1 - e * e) * Math.Sin(eRad);
        var v = Math.Atan2(yv, xv) * RadToDeg;
        return v + w;
    }

    private static double MoonLongitude(double d)
    {
        var n = 125.1228 - 0.0529538083 * d;
        var inclination = 5.1454;
        var w = 318.0634 + 0.1643573223 * d;
        var a = 60.2666;
        var e = 0.054900;
        var m = Normalize(115.3654 + 13.0649929509 * d);

        var eccAnomaly = m;
        for (var iteration = 0; iteration < 2; iteration++)
            eccAnomaly = m + e * RadToDeg * Math.Sin(eccAnomaly * DegToRad) * (1 + e * Math.Cos(eccAnomaly * DegToRad));

        var eRad = eccAnomaly * DegToRad;
        var xv = a * (Math.Cos(eRad) - e);
        var yv = a * Math.Sqrt(1 - e * e) * Math.Sin(eRad);
        var v = Math.Atan2(yv, xv) * RadToDeg;
        var r = Math.Sqrt(xv * xv + yv * yv);

        var nRad = n * DegToRad;
        var vwRad = (v + w) * DegToRad;
        var incRad = inclination * DegToRad;
        var xh = r * (Math.Cos(nRad) * Math.Cos(vwRad) - Math.Sin(nRad) * Math.Sin(vwRad) * Math.Cos(incRad));
        var yh = r * (Math.Sin(nRad) * Math.Cos(vwRad) + Math.Cos(nRad) * Math.Sin(vwRad) * Math.Cos(incRad));
        var longitude = Math.Atan2(yh, xh) * RadToDeg;

        var ms = Normalize(356.0470 + 0.9856002585 * d);
        var ws = 282.9404 + 4.70935E-5 * d;
        var ls = Normalize(ms + ws);
        var mm = m;
        var lm = Normalize(n + w + mm);
        var dd = Normalize(lm - ls);
        var f = Normalize(lm - n);

        var correction =
            -1.274 * Math.Sin((mm - 2 * dd) * DegToRad)
            + 0.658 * Math.Sin(2 * dd * DegToRad)
            - 0.186 * Math.Sin(ms * DegToRad)
            - 0.059 * Math.Sin((2 * mm - 2 * dd) * DegToRad)
            - 0.057 * Math.Sin((mm - 2 * dd + ms) * DegToRad)
            + 0.053 * Math.Sin((mm + 2 * dd) * DegToRad)
            + 0.046 * Math.Sin((2 * dd - ms) * DegToRad)
            + 0.041 * Math.Sin((mm - ms) * DegToRad)
            - 0.035 * Math.Sin(dd * DegToRad)
            - 0.031 * Math.Sin((mm + ms) * DegToRad)
            - 0.015 * Math.Sin((2 * f - 2 * dd) * DegToRad)
            + 0.011 * Math.Sin((mm - 4 * dd) * DegToRad);

        return longitude + correction;
    }

    private static double AscendantLongitude(DateTime utc, double latitude, double longitude)
    {
        var days = (utc - J2000).TotalDays;
        var centuries = days / 36525.0;
        var gmst = 280.46061837 + 360.98564736629 * days
            + 0.000387933 * centuries * centuries
            - centuries * centuries * centuries / 38710000.0;
        var lst = Normalize(gmst + longitude);
        var obliquity = 23.4393 - 3.563E-7 * days;

        var lstRad = lst * DegToRad;
        var epsRad = obliquity * DegToRad;
        var latRad = latitude * DegToRad;
        var ascendant = Math.Atan2(-Math.Cos(lstRad),
            Math.Sin(lstRad) * Math.Cos(epsRad) + Math.Tan(latRad) * Math.Sin(epsRad)) * RadToDeg;
        return Normalize(ascendant);
    }

    private static double Normalize(double degrees)
    {
        var value = degrees % 360.0;
        return value < 0 ? value + 360.0 : value;
    }
}
