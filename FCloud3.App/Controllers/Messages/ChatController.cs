using FCloud3.App.Services;
using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Messages;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    [Authorize]
    public class ChatController(ChatService chatService, OnlinePresenceTracker onlinePresence,
        TypingTracker typingTracker, HttpUserIdProvider httpUserIdProvider) : Controller
    {
        private readonly ChatService _chatService = chatService;
        private readonly OnlinePresenceTracker _onlinePresence = onlinePresence;
        private readonly TypingTracker _typingTracker = typingTracker;
        private readonly HttpUserIdProvider _httpUserIdProvider = httpUserIdProvider;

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
        public IActionResult Search(int userId, string? keyword = null, string? date = null, string? type = null, int senderId = 0)
        {
            var list = _chatService.TrySearchHistory(userId, keyword, date, type, senderId, out string? errmsg);
            if (list is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(list);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult Send([FromBody] ChatSendRequest req)
        {
            if (!_chatService.TrySend(req.ReceiverId, req.Content,
                    req.QuoteType, req.QuoteTargetId,
                    out ChatService.ChatMessageItem? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 12)]
        public IActionResult SendAttachment([FromForm] ChatAttachmentSendRequest req)
        {
            if (req.File is null)
                return this.ApiFailedResp("请选择要发送的图片或文件");
            using var stream = req.File.OpenReadStream();
            if (!_chatService.TrySendAttachment(
                    req.ReceiverId,
                    req.Content,
                    req.File.FileName,
                    req.File.Length,
                    stream,
                    req.QuoteType,
                    req.QuoteTargetId,
                    out ChatService.ChatMessageItem? result,
                    out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        public IActionResult Attachment(int messageId)
        {
            if (!_chatService.TryReadAttachment(messageId,
                    out ChatService.ChatAttachmentReadResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return File(result!.Stream, result.MimeType, result.DownloadName);
        }

        [HttpDelete]
        [UserTypeRestricted]
        public IActionResult Delete(int messageId)
            => this.ApiFailedResp("聊天记录消息不可删除，以保留完整记录");

        [UserTypeRestricted]
        public IActionResult MarkRead(int userId)
        {
            if (!_chatService.TryMarkRead(userId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult SetPinned(int userId, bool pinned)
        {
            if (!_chatService.TrySetPinned(userId, pinned, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        public IActionResult SetMuted(int userId, bool muted)
        {
            if (!_chatService.TrySetMuted(userId, muted, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        public IActionResult UserOnline(int userId)
        {
            if (userId <= 0)
                return this.ApiFailedResp("请指定要查询的用户");
            return this.ApiResp(new ChatUserOnlineResult
            {
                UserId = userId,
                Online = _onlinePresence.IsOnline(userId)
            });
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult Typing([FromBody] ChatTypingRequest req)
        {
            var userId = _httpUserIdProvider.Get();
            if (userId <= 0)
                return this.ApiFailedResp("未登录");
            if (req.ReceiverId <= 0)
                return this.ApiFailedResp("请指定聊天对象");
            _typingTracker.Touch(userId);
            return this.ApiResp();
        }

        [UserTypeRestricted]
        public IActionResult TypingState(int userId)
        {
            if (userId <= 0)
                return this.ApiFailedResp("请指定要查询的用户");
            return this.ApiResp(new ChatTypingStateResult
            {
                UserId = userId,
                Typing = _typingTracker.IsTyping(userId)
            });
        }

        [UserTypeRestricted]
        public IActionResult UnreadCount()
        {
            return this.ApiResp(_chatService.UnreadCount());
        }

        public class ChatUserOnlineResult
        {
            public int UserId { get; set; }
            public bool Online { get; set; }
        }

        public class ChatTypingStateResult
        {
            public int UserId { get; set; }
            public bool Typing { get; set; }
        }

        public class ChatTypingRequest
        {
            public int ReceiverId { get; set; }
        }

        public class ChatSendRequest
        {
            public int ReceiverId { get; set; }
            public string? Content { get; set; }
            public ChatQuoteType QuoteType { get; set; }
            public int QuoteTargetId { get; set; }
        }

        public class ChatAttachmentSendRequest
        {
            public int ReceiverId { get; set; }
            public string? Content { get; set; }
            public ChatQuoteType QuoteType { get; set; }
            public int QuoteTargetId { get; set; }
            public IFormFile? File { get; set; }
        }
    }
}
