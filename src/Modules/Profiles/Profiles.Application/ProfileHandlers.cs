using Auth.Contracts;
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
    IRequestHandler<UpdateProfile, MyProfile>, IRequestHandler<GetProfile, ProfileCard>,
    IRequestHandler<GetProfileBirthData, ProfileCompatibilityData>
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
            age = dob > today.AddYears(-years) ? years - 1 : years;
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

    private static bool ValidPhoto(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 1024 && !value.Any(char.IsControl) &&
        !value.Contains('\\') && !value.Any(char.IsWhiteSpace) &&
        (value.StartsWith("/images/", StringComparison.Ordinal) && value.Length > 8 &&
            !value.Contains("..") && !value[8..].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')) ||
         Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0);

    private static string[] MissingFields(Profile p)
    {
        var missing = new List<string>();
        if (p.BirthDate is null || p.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-18))
            missing.Add("birthDate");
        if (string.IsNullOrWhiteSpace(p.DisplayName)) missing.Add("displayName");
        if (string.IsNullOrWhiteSpace(p.Gender)) missing.Add("gender");
        if (string.IsNullOrWhiteSpace(p.City)) missing.Add("city");
        if (string.IsNullOrWhiteSpace(p.Bio)) missing.Add("bio");
        if (p.Interests.Length == 0) missing.Add("interests");
        if (p.Goals.Length == 0) missing.Add("goals");
        if (p.Photos.Length == 0 && p.AvatarUrl is null) missing.Add("photos");
        return missing.ToArray();
    }

    private static MyProfile Private(Profile p) => new(Card(p), p.Visible, p.BirthDate, p.BirthTime, p.BirthCity,
        p.OnboardingCompleted, MissingFields(p));

    public async Task<MyProfile> Handle(GetMyProfile q, CancellationToken ct) => Private(await Own(q.Actor, ct));

    public async Task<ProfileCard> Handle(GetProfile q, CancellationToken ct)
    {
        if (q.Actor == q.UserId) return Card(await Own(q.Actor, ct));
        var profile = await store.Find(q.UserId, ct);
        if (profile is not { Visible: true, OnboardingCompleted: true }) throw Missing();
        var card = Card(profile);
        var mine = await Own(q.Actor, ct);
        if (card.Age is null or < 18 || !mine.OnboardingCompleted || Card(mine).Age is null or < 18 ||
            await access.IsBlocked(q.Actor, q.UserId, ct)) throw Missing();
        return card;
    }

    private static ProfileCompatibilityData CompatibilityData(Profile p) =>
        new(p.UserId, p.Username, p.DisplayName, p.BirthDate, p.BirthTime, p.BirthCity, p.Sign, p.Interests, p.Goals);

    public async Task<ProfileCompatibilityData> Handle(GetProfileBirthData q, CancellationToken ct)
    {
        var mine = await Own(q.Actor, ct);
        if (q.Actor == q.UserId) return CompatibilityData(mine);
        var profile = await store.Find(q.UserId, ct);
        if (profile is not { Visible: true, OnboardingCompleted: true } ||
            Card(profile).Age is null or < 18 ||
            !mine.OnboardingCompleted || Card(mine).Age is null or < 18 ||
            await access.IsBlocked(q.Actor, q.UserId, ct)) throw Missing();
        return CompatibilityData(profile);
    }

    public async Task<MyProfile> Handle(UpdateProfile command, CancellationToken ct)
    {
        var p = await Own(command.Actor, ct);
        var change = command.Changes;
        var name = change.DisplayName?.Trim() ?? p.DisplayName;
        var city = change.City?.Trim() ?? p.City;
        var bio = change.Bio?.Trim() ?? p.Bio;
        var photos = change.Photos ?? p.Photos;
        if (name.Length > 80 || name.Any(char.IsControl) ||
            city.Length > 120 || city.Any(char.IsControl) || bio.Length > 500 || bio.Contains('\0'))
            throw new ProfileException(400, "Проверьте имя (до 80), город (до 120) и описание (до 500 символов).");
        if (photos.Length > 6 || photos.Distinct().Count() != photos.Length ||
            photos.Any(url => !ValidPhoto(url)))
            throw new ProfileException(400, "Можно указать до шести разных ссылок на фотографии.");
        p.AvatarUrl = Field(change.AvatarUrl, p.AvatarUrl, 1024);
        if (p.AvatarUrl != null && !ValidPhoto(p.AvatarUrl)) throw new ProfileException(400, "Проверьте ссылку на аватар.");
        p.Gender = Field(change.Gender, p.Gender, 40);
        p.Sign = Field(change.Sign, p.Sign, 40);
        p.Interests = Tags(change.Interests ?? p.Interests);
        p.Goals = Tags(change.Goals ?? p.Goals);
        p.DisplayName = name;
        p.Bio = bio;
        p.City = city;
        p.Photos = photos;
        // Visibility is an explicit choice. A partial update must never publish a draft.
        var missing = MissingFields(p);
        p.OnboardingCompleted = missing.Length == 0;
        if (change.Visible == true && !p.OnboardingCompleted)
            throw new ProfileException(400, "Для публикации заполните поля: " + string.Join(", ", missing));
        p.Visible = p.OnboardingCompleted && (change.Visible ?? p.Visible);
        p.UpdatedAt = DateTime.UtcNow;
        await store.Save(ct);
        return Private(p);
    }
}
