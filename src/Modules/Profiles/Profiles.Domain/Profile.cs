namespace Profiles.Domain;

public sealed class Profile
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public string[] Interests { get; set; } = [];
    public string[] Goals { get; set; } = [];
    public string? Sign { get; set; }
    public string? Gender { get; set; }
    public string DisplayName { get; set; } = "";
    public string Bio { get; set; } = "";
    public string City { get; set; } = "";
    public string[] Photos { get; set; } = [];
    public bool Visible { get; set; }
    public bool OnboardingCompleted { get; set; }
    public DateOnly? BirthDate { get; set; }
    public TimeOnly? BirthTime { get; set; }
    public string? BirthCity { get; set; }
    public DateTime UpdatedAt { get; set; }
}
