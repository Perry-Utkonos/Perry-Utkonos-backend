using Chat.Contracts;
using Chat.Domain;
using MediatR;

namespace Chat.Application;

public sealed class ChatHandlers(IChatService chat) :
    IRequestHandler<CreateConversation, ConversationDto>,
    IRequestHandler<ListConversations, ConversationDto[]>,
    IRequestHandler<SendMessage, MessageDto>,
    IRequestHandler<GetHistory, MessageDto[]>,
    IRequestHandler<MarkRead>,
    IRequestHandler<GetReads, ReadDto[]>
{
    public async Task<ConversationDto> Handle(CreateConversation c, CancellationToken ct) =>
        Map(await chat.Create(c.Actor, c.PeerId, ct));

    public async Task<ConversationDto[]> Handle(ListConversations q, CancellationToken ct) =>
        (await chat.List(q.Actor, ct)).Select(Map).ToArray();

    public async Task<MessageDto> Handle(SendMessage c, CancellationToken ct) =>
        Map(await chat.Send(c.ConversationId, c.Actor, c.Message, ct));

    public async Task<MessageDto[]> Handle(GetHistory q, CancellationToken ct) =>
        (await chat.History(q.ConversationId, q.Actor, q.Before, q.After, q.Limit, ct)).Select(Map).ToArray();

    public Task Handle(MarkRead c, CancellationToken ct) =>
        chat.MarkRead(c.ConversationId, c.Actor, c.Sequence, ct);

    public async Task<ReadDto[]> Handle(GetReads q, CancellationToken ct) =>
        (await chat.GetReads(q.ConversationId, q.Actor, ct))
            .Select(r => new ReadDto(r.ConversationId, r.UserId, r.Sequence)).ToArray();

    private static ConversationDto Map(Conversation c) => new(c.Id, c.UserA, c.UserB, c.Sequence, c.CreatedAt);
    private static MessageDto Map(Message m) =>
        new(m.Id, m.ConversationId, m.SenderId, m.ClientMessageId, m.Sequence, m.Body, m.CreatedAt);
}
