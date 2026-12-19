using System.Security.Cryptography;
using System.Text;
using Chat.Application;
using MediatR;
using Profiles.Contracts;
using Tarot.Contracts;

namespace Tarot.Application;

public sealed class DrawTarotReadingHandler(IChatService chat, ISender sender, ITarotInterpreter interpreter)
    : IRequestHandler<DrawTarotReading, TarotReadingDto>
{
    public async Task<TarotReadingDto> Handle(DrawTarotReading request, CancellationToken cancellationToken)
    {
        var question = request.Question?.Trim();
        if (question is { Length: > 300 } || question?.Any(char.IsControl) == true)
            throw new TarotException(400, "Вопрос должен быть не длиннее 300 символов.");
        if (string.IsNullOrEmpty(question)) question = null;

        var conversation = await chat.RequireMember(request.ConversationId, request.Actor, cancellationToken);
        var peerId = conversation.UserA == request.Actor ? conversation.UserB : conversation.UserA;

        var mine = await sender.Send(new GetMyProfile(request.Actor), cancellationToken);
        var myCard = new ProfileCardData(request.Actor, NameOf(mine.Card), SummaryOf(mine.Card));

        ProfileCardData peerCard;
        try
        {
            var peer = await sender.Send(new GetProfile(request.Actor, peerId), cancellationToken);
            peerCard = new ProfileCardData(peerId, NameOf(peer), SummaryOf(peer));
        }
        catch (ProfileException)
        {
            peerCard = new ProfileCardData(peerId, "Собеседник", "Профиль скрыт");
        }

        var deck = new List<ProfileCardData> { myCard, peerCard };
        for (var i = deck.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }

        var cards = new List<TarotCardDto>(deck.Count);
        var prompt = new StringBuilder();
        prompt.AppendLine(question is null ? "Гадание для пары после мэтча." : $"Вопрос: {question}");
        prompt.AppendLine("Карты-профили участников после перемешивания и переворачивания:");
        for (var i = 0; i < deck.Count; i++)
        {
            var reversed = RandomNumberGenerator.GetInt32(2) == 0;
            var card = deck[i];
            cards.Add(new TarotCardDto(card.UserId, card.Name, reversed, card.Summary));
            // Do not forward either member's personal profile to an external provider.
            prompt.AppendLine($"{i + 1}. {(reversed ? "Перевёрнутая" : "Прямая")} карта участника пары.");
        }
        prompt.Append("Сделай короткое гадание для этой пары.");

        var ai = await interpreter.InterpretAsync(prompt.ToString(), cancellationToken);
        await chat.RequireMember(request.ConversationId, request.Actor, cancellationToken);
        var interpretation = ai ?? BuildFallback(question, cards);
        return new TarotReadingDto(Guid.NewGuid(), request.ConversationId, cards.ToArray(),
            interpretation, ai is not null, DateTimeOffset.UtcNow);
    }

    private static string BuildFallback(string? question, IReadOnlyList<TarotCardDto> cards)
    {
        var reversed = cards.Count(c => c.Reversed);
        var tone = reversed switch
        {
            0 => "Обе карты выпали прямо — хороший момент для открытого разговора и совместных планов.",
            1 => "Одна карта перевёрнута: в паре есть тема, которую стоит обсудить бережно и без спешки.",
            _ => "Обе карты перевёрнуты: не торопите события, дайте друг другу время и больше слушайте."
        };
        var subject = question is null ? "Для вашей пары" : $"На вопрос «{question}»";
        return $"{subject} карты выпали так: {string.Join(" и ", cards.Select(c => c.Name))}. {tone}";
    }

    private static string NameOf(ProfileCard card) =>
        string.IsNullOrWhiteSpace(card.DisplayName) ? card.Username : card.DisplayName;

    private static string SummaryOf(ProfileCard card)
    {
        var parts = new List<string>();
        if (card.Age is { } age) parts.Add($"{age} лет");
        if (!string.IsNullOrWhiteSpace(card.City)) parts.Add($"город {card.City}");
        if (!string.IsNullOrWhiteSpace(card.Sign)) parts.Add($"знак {card.Sign}");
        if (card.Interests.Length > 0) parts.Add($"интересы: {string.Join(", ", card.Interests.Take(3))}");
        if (card.Goals.Length > 0) parts.Add($"цели: {string.Join(", ", card.Goals.Take(2))}");
        if (!string.IsNullOrWhiteSpace(card.Bio))
            parts.Add(card.Bio.Length > 140 ? card.Bio[..140] + "…" : card.Bio);
        return parts.Count == 0 ? "Анкета без подробностей" : string.Join("; ", parts);
    }

    private sealed record ProfileCardData(Guid UserId, string Name, string Summary);
}
