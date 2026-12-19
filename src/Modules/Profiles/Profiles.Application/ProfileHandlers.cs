using Auth.Contracts;
using System.Globalization;
using System.Text.Json;
using MediatR;
using Profiles.Contracts;
using Profiles.Domain;

namespace Profiles.Application;

public interface IProfileStore : IProfileDirectory
{
    Task<Profile?> Find(Guid id, CancellationToken ct);
    Task Save(CancellationToken ct);
}

public sealed class ProfileHandlers(IProfileStore store, IProfileAccess access) :
    INotificationHandler<UserRegisteredEvent>, IRequestHandler<GetMyProfile, MyProfile>,
    IRequestHandler<UpdateProfile, MyProfile>, IRequestHandler<GetProfile, ProfileCard>
{
    public Task Handle(UserRegisteredEvent e, CancellationToken ct) => store.Ensure(e.UserId, ct);

    private async Task<Profile> Own(Guid actor, CancellationToken ct)
    {
        // First login can race the registration outbox.
        if (await store.Find(actor, ct) is { } existing) return existing;
        await store.Ensure(actor, ct);
        return await store.Find(actor, ct) ?? throw Missing();
    }

    private static ProfileException Missing() => new(404, "Анкета не найдена.");
    public static ProfileCard Card(Profile p)
    {
        int? age = null;
        if (p.BirthDate is { } dob)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var years = today.Year - dob.Year;
            age = dob.AddYears(years) > today ? years - 1 : years;
        }
        return new(p.UserId, p.Username, p.DisplayName, p.Bio, p.City, p.Photos, p.AvatarUrl,
            p.Interests, p.Goals, p.Sign, p.Gender, age);
    }

    private static string? Field(JsonElement field, string? previous, int max) => field.ValueKind switch
    {
        JsonValueKind.Undefined => previous,
        JsonValueKind.Null => null,
        JsonValueKind.String when field.GetString()!.Length <= max && !field.GetString()!.Any(char.IsControl)
            => field.GetString()!.Trim(),
        _ => throw new ProfileException(400, "Некорректное поле анкеты.")
    };

    private static string[] Tags(string[] items)
    {
        if (items.Length > 50 || items.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 80 || x.Any(char.IsControl))
            || items.Sum(x => x.Length) > 500) throw new ProfileException(400, "Проверьте интересы и цели.");
        return items.Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static DateOnly? DateField(JsonElement field, DateOnly? previous)
    {
        if (field.ValueKind == JsonValueKind.Undefined) return previous;
        if (field.ValueKind == JsonValueKind.Null) return null;
        if (field.ValueKind != JsonValueKind.String ||
            !DateOnly.TryParseExact(field.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ProfileException(400, "Проверьте дату рождения (YYYY-MM-DD, не в будущем).");
        return date;
    }

    private static TimeOnly? TimeField(JsonElement field, TimeOnly? previous)
    {
        if (field.ValueKind == JsonValueKind.Undefined) return previous;
        if (field.ValueKind == JsonValueKind.Null) return null;
        if (field.ValueKind != JsonValueKind.String ||
            !TimeOnly.TryParseExact(field.GetString(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ProfileException(400, "Проверьте время рождения (HH:mm).");
        return time;
    }

    private static bool ValidPhoto(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 1024 && !value.Any(char.IsControl) &&
        !value.Contains('\\') && (value.StartsWith("/images/", StringComparison.Ordinal) && !value.Contains("..") ||
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0);
    private static MyProfile Private(Profile p) => new(Card(p), p.Visible, p.BirthDate, p.BirthTime, p.BirthCity);

    public async Task<MyProfile> Handle(GetMyProfile q, CancellationToken ct) => Private(await Own(q.Actor, ct));

    public async Task<ProfileCard> Handle(GetProfile q, CancellationToken ct)
    {
        if (q.Actor == q.UserId) return Card(await Own(q.Actor, ct));
        var profile = await store.Find(q.UserId, ct);
        if (profile is null || !profile.Visible || Card(profile).Age is < 18 ||
            Card(await Own(q.Actor, ct)).Age is < 18 || await access.IsBlocked(q.Actor, q.UserId, ct)) throw Missing();
        return Card(profile);
    }

    public async Task<MyProfile> Handle(UpdateProfile command, CancellationToken ct)
    {
        var p = await Own(command.Actor, ct);
        var change = command.Changes;
        var name = change.DisplayName?.Trim() ?? p.DisplayName;
        var city = change.City?.Trim() ?? p.City;
        var bio = change.Bio?.Trim() ?? p.Bio;
        var photos = change.Photos ?? p.Photos;
        if (name.Length is < 1 or > 80 || name.Any(char.IsControl) ||
            city.Length > 120 || city.Any(char.IsControl) || bio.Length > 500 || bio.Contains('\0'))
            throw new ProfileException(400, "Проверьте имя (1–80), город (до 120) и описание (до 500 символов).");
        if (photos.Length > 6 || photos.Distinct().Count() != photos.Length ||
            photos.Any(url => !ValidPhoto(url)))
            throw new ProfileException(400, "Можно указать до шести разных ссылок на фотографии.");
        p.AvatarUrl = Field(change.AvatarUrl, p.AvatarUrl, 1024);
        if (p.AvatarUrl != null && !ValidPhoto(p.AvatarUrl)) throw new ProfileException(400, "Проверьте ссылку на аватар.");
        p.Gender = Field(change.Gender, p.Gender, 40);
        p.Sign = Field(change.Sign, p.Sign, 40);
        var birthDate = DateField(change.BirthDate, p.BirthDate);
        var birthTime = TimeField(change.BirthTime, p.BirthTime);
        var birthCity = Field(change.BirthCity, p.BirthCity, 120);
        if (birthTime.HasValue && !birthDate.HasValue)
            throw new ProfileException(400, "Укажите дату рождения вместе со временем.");
        p.BirthDate = birthDate;
        p.BirthTime = birthTime;
        p.BirthCity = string.IsNullOrWhiteSpace(birthCity) ? null : birthCity;
        p.Interests = Tags(change.Interests ?? p.Interests);
        p.Goals = Tags(change.Goals ?? p.Goals);
        p.DisplayName = name;
        p.Bio = bio;
        p.City = city;
        p.Photos = photos;
        p.Visible = change.Visible ?? p.Visible;
        p.UpdatedAt = DateTime.UtcNow;
        await store.Save(ct);
        return Private(p);
    }
}
