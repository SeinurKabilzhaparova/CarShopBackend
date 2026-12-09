using CarShopFinal.Domain.Models;

namespace CarShopFinal.Domain.Interfaces;

public record ConversationRef(Guid ListingId, Guid OtherUserId);

public record UnreadConversation(Guid ListingId, Guid OtherUserId, int Count);
public record ConversationRead(Guid ListingId, Guid SenderId, Guid ReceiverId, DateTime ThroughCreatedAt);

public interface IChatMessageRepository
{
    Task SaveMessageAsync(ChatMessage message);
    Task<List<ChatMessage>> GetAllMessagesAsync(Guid userID, Guid otherUserID, Guid listingID);
    Task<ConversationRead?> MarkAsReadAsync(Guid receiverId, Guid senderId, Guid listingId, Guid throughId, CancellationToken cancellationToken);
    Task<List<UnreadConversation>> GetUnreadAsync(Guid receiverId, CancellationToken cancellationToken);
    Task<List<ConversationRef>> GetConversationsAsync(Guid userID);
}