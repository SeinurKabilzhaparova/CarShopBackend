using System.Security.Claims;
using CarShopFinal.Domain.Interfaces;
using CarShopFinal.WebApi.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CarShopFinal.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]

public class ChatController:ControllerBase
{
    private readonly IChatMessageRepository _chatMessageRepository;
    private readonly IHubContext<ChatHub> _hub;

    public ChatController(IChatMessageRepository chatMessageRepository, IHubContext<ChatHub> hub)
    {
        _chatMessageRepository = chatMessageRepository;
        _hub = hub;
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> GetConversations()
    {
        var me = GetMe();
        var conversations = await _chatMessageRepository.GetConversationsAsync(me);
        return Ok(conversations);
    }

    [HttpGet("history/{listingId:guid}/{userId:guid}")]
    public async Task<IActionResult> GetHistory(Guid listingId, Guid userId)
    {
        var me = GetMe();
        var messages = await _chatMessageRepository.GetAllMessagesAsync(me, userId, listingId);
        return Ok(messages);
    }

    [HttpGet("unread")]
    public async Task<IActionResult> GetUnread(CancellationToken cancellationToken)
    {
        return Ok(await _chatMessageRepository.GetUnreadAsync(GetMe(), cancellationToken));
    }

    [HttpPost("read/{listingId:guid}/{senderId:guid}/{throughId:guid}")]
    public async Task<IActionResult> MarkAsRead(
        Guid listingId, Guid senderId, Guid throughId, CancellationToken cancellationToken)
    {
        var receipt = await _chatMessageRepository.MarkAsReadAsync(
            GetMe(), senderId, listingId, throughId, cancellationToken);
        if (receipt is null) return NotFound();

        // Both actual participants can update read receipts on their open devices.
        await _hub.Clients.Users(new[] { senderId.ToString(), receipt.ReceiverId.ToString() })
            .SendAsync("ReceiveMarkAsRead", receipt);
        return Ok(receipt);
    }

    private Guid GetMe()
    {
        var claim = User?.FindFirst(ClaimTypes.NameIdentifier);
        if (claim == null)
            throw new UnauthorizedAccessException("User is not authenticatate");
        return Guid.Parse(claim.Value);
    }
}
