using MediatR;

namespace Tarot.Contracts;

public sealed record DrawTarotReading(Guid Actor, Guid ConversationId, string? Question = null)
    : IRequest<TarotReadingDto>;

public sealed record TarotCardDto(Guid UserId, string Name, bool Reversed, string ProfileSummary);

public sealed record TarotReadingDto(
    Guid ReadingId,
    Guid ConversationId,
    TarotCardDto[] Cards,
    string Interpretation,
    bool GeneratedByAi,
    DateTimeOffset CreatedAt);

public sealed class TarotException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
