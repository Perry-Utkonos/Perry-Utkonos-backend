using MediatR;
using System.Text.Json;

namespace Profiles.Contracts;

public sealed record ProfileCard(Guid Id, string Username, string DisplayName, string Bio, string City, string[] Photos,
    string? AvatarUrl, string[] Interests, string[] Goals, string? Sign, string? Gender, int? Age);
public sealed record MyProfile(ProfileCard Card, bool Visible, DateOnly? BirthDate, TimeOnly? BirthTime, string? BirthCity,
    bool OnboardingCompleted, string[] MissingFields);
public sealed record ProfileChanges(string? DisplayName, string? Bio, string? City, string[]? Photos, bool? Visible,
    string[]? Interests = null, string[]? Goals = null, JsonElement AvatarUrl = default,
    JsonElement Sign = default, JsonElement Gender = default);
public sealed record GetMyProfile(Guid Actor) : IRequest<MyProfile>;
public sealed record UpdateProfile(Guid Actor, ProfileChanges Changes) : IRequest<MyProfile>;
public sealed record GetProfile(Guid Actor, Guid UserId) : IRequest<ProfileCard>;
// Server-side data for modules that need birth data without exposing it to clients.
public sealed record ProfileCompatibilityData(Guid UserId, string Username, string DisplayName,
    DateOnly? BirthDate, TimeOnly? BirthTime, string? BirthCity, string? Sign,
    string[] Interests, string[] Goals);
public sealed record GetProfileBirthData(Guid Actor, Guid UserId) : IRequest<ProfileCompatibilityData>;
public interface IProfileDirectory
{
    Task Ensure(Guid actor, CancellationToken ct);
    Task<ProfileCard[]> Cards(Guid[] ids, CancellationToken ct);
}
public interface IProfileAccess
{
    Task<bool> IsBlocked(Guid actor, Guid peer, CancellationToken ct);
}
public sealed class ProfileException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
