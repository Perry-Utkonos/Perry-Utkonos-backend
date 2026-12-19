using System.Globalization;
using Compatibility.Contracts;

namespace Compatibility.Application;

internal static class CompatibilityMath
{
    public static int SumDigits(int n)
    {
        n = Math.Abs(n);
        var sum = 0;
        while (n > 0)
        {
            sum += n % 10;
            n /= 10;
        }
        return sum;
    }

    public static int Red22(int n)
    {
        while (n > 22) n = SumDigits(n);
        return n;
    }

    public static int Red9(int n)
    {
        while (n > 9) n = SumDigits(n);
        return n;
    }

    public static double Clamp(double value, double min, double max) => Math.Min(max, Math.Max(min, value));

    public static double Round1(double value) => Math.Round(value, 1, MidpointRounding.AwayFromZero);

    public static double Round4(double value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

    public static double Norm360(double value)
    {
        var result = value % 360;
        return result < 0 ? result + 360 : result;
    }

    // диапазон (-180, 180]
    public static double Norm180(double value)
    {
        var result = ((value + 180) % 360 + 360) % 360 - 180;
        return result <= -180 + 1e-12 ? result + 360 : result;
    }

    public static double Rad(double degrees) => degrees * Math.PI / 180.0;
    public static double Deg(double radians) => radians * 180.0 / Math.PI;
}

internal sealed record PlaceData(string? Name, double Lat, double Lon);

internal sealed class PersonData
{
    public required string Label { get; init; }
    public required DateOnly BirthDate { get; init; }
    public string? BirthTimeRaw { get; init; }
    public string TimeAccuracy { get; init; } = "exact";
    public TimeOnly? BirthTime { get; init; }
    public bool HasTime { get; init; }
    public TimeZoneInfo? TimeZone { get; init; }
    public string? TzId { get; init; }
    public PlaceData? Place { get; init; }
    public string? Name { get; init; }
    public int CompletenessLevel { get; init; }

    public string Completeness => $"L{CompletenessLevel}";
    public string Who => string.IsNullOrEmpty(Name) ? Label.ToUpperInvariant() : Name;
    public bool HasPlace => Place is not null;
    public bool ExactTime => HasTime && TimeAccuracy == "exact";
    public bool ApproxTime => HasTime && TimeAccuracy == "approx";

    public CompatibilityPersonSummaryDto ToSummary() => new(
        BirthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        HasTime ? BirthTime?.ToString("HH:mm", CultureInfo.InvariantCulture) : null,
        Place is null ? null : new CompatibilityPlaceInput(Place.Name, Place.Lat, Place.Lon),
        Name);

    // уверенность астроблоков по таблице 5.2
    public (double Synastry, double Composite) AstroConfidence()
    {
        if (ExactTime && HasPlace) return (1.00, 1.00);
        if (ExactTime && !HasPlace) return (0.75, 0.80);
        if (ApproxTime && HasPlace) return (0.70, 0.70);
        if (ApproxTime && !HasPlace) return (0.55, 0.60);
        if (!HasTime && HasPlace) return (0.50, 0.50);
        return (0.45, 0.45);
    }

    public static PersonData Parse(CompatibilityPersonInput? input, string label)
    {
        if (input is null)
            throw new CompatibilityException(400, $"{label}: передайте данные человека.");

        var dateText = input.BirthDate?.Trim();
        if (!DateOnly.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
            throw new CompatibilityException(400, $"{label}.birth_date: нужна дата в формате YYYY-MM-DD.");
        if (date.Year is < 1900 or > 2100)
            throw new CompatibilityException(400, $"{label}.birth_date: год должен быть в диапазоне 1900–2100.");

        var timeText = input.BirthTime?.Trim();
        var hasTimeText = !string.IsNullOrWhiteSpace(timeText);
        TimeOnly? parsedTime = null;
        if (hasTimeText)
        {
            if (!TimeOnly.TryParseExact(timeText, "HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var time))
                throw new CompatibilityException(400, $"{label}.birth_time: нужно время в формате HH:MM (00:00–23:59).");
            parsedTime = time;
        }

        var accuracy = input.TimeAccuracy?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(accuracy)) accuracy = "exact";
        if (accuracy is not ("exact" or "approx" or "unknown"))
            throw new CompatibilityException(400, $"{label}.time_accuracy: допустимо exact, approx или unknown.");

        var tzId = input.Tz?.Trim();
        if (string.IsNullOrEmpty(tzId)) tzId = null;
        TimeZoneInfo? tz = null;
        if (tzId is not null)
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(tzId); }
            catch (Exception) when (tzId.Length > 0)
            {
                throw new CompatibilityException(400, $"{label}.tz: неизвестный часовой пояс {tzId}.");
            }
        }
        if (hasTimeText && tzId is null)
            throw new CompatibilityException(400, $"{label}.tz: часовой пояс обязателен, если указано время рождения.");
        if (input.Place is not null && tzId is null)
            throw new CompatibilityException(400, $"{label}.tz: часовой пояс обязателен, если указано место рождения.");

        PlaceData? place = null;
        if (input.Place is not null)
        {
            if (input.Place.Lat is not { } lat || input.Place.Lon is not { } lon ||
                double.IsNaN(lat) || double.IsNaN(lon) || double.IsInfinity(lat) || double.IsInfinity(lon))
                throw new CompatibilityException(400, $"{label}.place: нужны координаты lat и lon в градусах.");
            if (lat is < -90 or > 90)
                throw new CompatibilityException(400, $"{label}.place.lat: широта должна быть от -90 до 90.");
            if (lon is < -180 or > 180)
                throw new CompatibilityException(400, $"{label}.place.lon: долгота должна быть от -180 до 180.");
            var placeName = input.Place.Name?.Trim();
            if (placeName?.Length > 200 || placeName?.Any(char.IsControl) == true)
                throw new CompatibilityException(400, $"{label}.place.name: слишком длинное или некорректное название места.");
            place = new PlaceData(string.IsNullOrEmpty(placeName) ? null : placeName, lat, lon);
        }

        var name = input.Name?.Trim();
        if (name?.Length > 200 || name?.Any(char.IsControl) == true)
            throw new CompatibilityException(400, $"{label}.name: имя не длиннее 200 символов, без управляющих символов.");
        if (string.IsNullOrEmpty(name)) name = null;

        var hasTime = hasTimeText && accuracy != "unknown";
        var level = 1;
        if (hasTime && accuracy == "exact" && place is not null) level = 3;
        else if (hasTime) level = 2;

        return new PersonData
        {
            Label = label,
            BirthDate = date,
            BirthTimeRaw = hasTimeText ? timeText : null,
            TimeAccuracy = accuracy,
            BirthTime = hasTime ? parsedTime : null,
            HasTime = hasTime,
            TimeZone = tz,
            TzId = tzId,
            Place = place,
            Name = name,
            CompletenessLevel = level
        };
    }
}
