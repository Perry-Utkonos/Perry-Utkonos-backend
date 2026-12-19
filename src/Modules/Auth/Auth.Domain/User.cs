namespace Auth.Domain;

public sealed class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string NormalizedUsername { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string ZodiacSign { get; set; } = string.Empty;
    public DateOnly? BirthDate { get; set; }
    public TimeOnly? BirthTime { get; set; }
    public string? BirthCity { get; set; }
    public double? BirthLatitude { get; set; }
    public double? BirthLongitude { get; set; }
    public int? BirthUtcOffsetMinutes { get; set; }
    public string? NatalChart { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
