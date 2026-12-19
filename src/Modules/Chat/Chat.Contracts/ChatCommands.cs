using MediatR;

namespace Chat.Contracts;

public sealed record ConversationDto(Guid Id, Guid UserA, Guid UserB, long Sequence, DateTime CreatedAt);
public sealed record MessageDto(Guid Id, Guid ConversationId, Guid SenderId, Guid ClientMessageId,
    long Sequence, string Body, DateTime CreatedAt);
public sealed record ReadDto(Guid ConversationId, Guid UserId, long Sequence);

// Actor is supplied by the authenticated host, never deserialized from a client command.
public sealed record CreateConversation(Guid Actor, Guid PeerId) : IRequest<ConversationDto>;
public sealed record ListConversations(Guid Actor) : IRequest<ConversationDto[]>;
public sealed record SendMessage(Guid Actor, Guid ConversationId, SendRequest Message) : IRequest<MessageDto>;
public sealed record GetHistory(Guid Actor, Guid ConversationId, long? Before, long? After, int Limit) : IRequest<MessageDto[]>;
public sealed record MarkRead(Guid Actor, Guid ConversationId, long Sequence) : IRequest;
public sealed record GetReads(Guid Actor, Guid ConversationId) : IRequest<ReadDto[]>;
public sealed record MessageSentEvent(Guid EventId, Guid RecipientId, MessageDto Message) : INotification;
