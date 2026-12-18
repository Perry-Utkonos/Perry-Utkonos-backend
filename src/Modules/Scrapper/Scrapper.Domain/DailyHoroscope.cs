namespace Scrapper.Domain;

public sealed class DailyHoroscope
{
    public string ZodiacSign { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
