using CarShopFinal.Domain.Interfaces;
using CarShopFinal.Domain.Models;
using CarShopFinal.Persistance.Context;
using Microsoft.EntityFrameworkCore;

namespace CarShopFinal.Persistance.Repositories;

public class ChatMessageRepository:IChatMessageRepository
{
    private readonly CarDbContext _context;
    public ChatMessageRepository(CarDbContext context)
    {
        _context = context;
    }
    
    public async Task SaveMessageAsync(ChatMessage message)
    {
        _context.ChatMessages.Add(message);
        await _context.SaveChangesAsync();
    }

    public async Task<List<ChatMessage>> GetAllMessagesAsync(Guid userID, Guid otherUserID, Guid listingID)
    {
        return await _context.ChatMessages
            .Where(c => c.listingID == listingID &&
                ((c.senderID == userID && c.receiverID == otherUserID) ||
                 (c.senderID == otherUserID && c.receiverID == userID)))
            .OrderBy(z => z.CreatedAt).ToListAsync();
    }

    public async Task<ConversationRead?> MarkAsReadAsync(
        Guid receiverId, Guid senderId, Guid listingId, Guid throughId, CancellationToken cancellationToken)
    {
        var incoming = _context.ChatMessages.Where(m =>
            m.receiverID == receiverId && m.senderID == senderId && m.listingID == listingId);
        var through = await incoming.Where(m => m.Id == throughId)
            .Select(m => (DateTime?)m.CreatedAt)
            .SingleOrDefaultAsync(cancellationToken);
        if (through is null) return null;

        var now = DateTime.UtcNow;
        await incoming.Where(m => !m.isRead && m.CreatedAt <= through.Value)
            .ExecuteUpdateAsync(update => update
                .SetProperty(m => m.isRead, true)
                .SetProperty(m => m.UpdatedAt, (DateTime?)now), cancellationToken);
        return new ConversationRead(listingId, senderId, receiverId, through.Value);
    }

    public Task<List<UnreadConversation>> GetUnreadAsync(Guid receiverId, CancellationToken cancellationToken)
    {
        return _context.ChatMessages
            .Where(m => m.receiverID == receiverId && !m.isRead)
            .GroupBy(m => new { m.listingID, m.senderID })
            .Select(g => new UnreadConversation(g.Key.listingID, g.Key.senderID, g.Count()))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ConversationRef>> GetConversationsAsync(Guid userID)
    {
        var sent = await _context.ChatMessages
            .Where(m => m.senderID == userID)
            .Select(m => new { m.listingID, other = m.receiverID })
            .Distinct()
            .ToListAsync();

        var received = await _context.ChatMessages
            .Where(m => m.receiverID == userID)
            .Select(m => new { m.listingID, other = m.senderID })
            .Distinct()
            .ToListAsync();

        return sent.Concat(received)
            .DistinctBy(x => (x.listingID, x.other))
            .Select(x => new ConversationRef(x.listingID, x.other))
            .ToList();
    }
}