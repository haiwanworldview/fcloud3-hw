using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    [Authorize]
    public class ChatController(ChatService chatService) : Controller
    {
        private readonly ChatService _chatService = chatService;

        [UserTypeRestricted]
        public IActionResult Conversations()
        {
            return this.ApiResp(_chatService.Conversations());
        }

        [UserTypeRestricted]
        public IActionResult Messages(int userId, int beforeId = 0, int afterId = 0)
        {
            if (!_chatService.TryGetHistory(userId, beforeId, afterId,
                    out ChatService.ChatHistoryResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult Send([FromBody] ChatSendRequest req)
        {
            if (!_chatService.TrySend(req.ReceiverId, req.Content,
                    out ChatService.ChatMessageItem? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        public IActionResult MarkRead(int userId)
        {
            if (!_chatService.TryMarkRead(userId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [UserTypeRestricted]
        public IActionResult UnreadCount()
        {
            return this.ApiResp(_chatService.UnreadCount());
        }

        public class ChatSendRequest
        {
            public int ReceiverId { get; set; }
            public string? Content { get; set; }
        }
    }
}
