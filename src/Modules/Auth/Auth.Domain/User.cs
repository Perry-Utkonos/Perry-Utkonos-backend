namespace Auth.Domain;

public sealed class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string NormalizedUsername { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string ZodiacSign { get; set; } = string.Empty;
    public DateOnly? BirthDate { get; set; }
    public TimeOnly? BirthTime { get; set; }
    public string? BirthCity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
