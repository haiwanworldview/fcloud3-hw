using FCloud3.App.Services.Filters;
using FCloud3.Entities.Messages;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    [Authorize]
    public class GroupChatController(GroupChatService groupChatService) : Controller
    {
        private readonly GroupChatService _groupChatService = groupChatService;

        [UserTypeRestricted]
        public IActionResult Groups()
        {
            return this.ApiResp(_groupChatService.Groups());
        }

        [UserTypeRestricted]
        public IActionResult Messages(int groupId, int beforeId = 0, int afterId = 0)
        {
            if (!_groupChatService.TryGetHistory(groupId, beforeId, afterId,
                out GroupChatHistoryResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        public IActionResult Search(int groupId, string? keyword = null, string? date = null, string? type = null, int senderId = 0)
        {
            var list = _groupChatService.TrySearchHistory(groupId, keyword, date, type, senderId, out string? errmsg);
            if (list is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(list);
        }

        [UserTypeRestricted]
        public IActionResult MarkRead(int groupId)
        {
            if (!_groupChatService.TryMarkRead(groupId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        public IActionResult UnreadCount()
        {
            return this.ApiResp(_groupChatService.UnreadCount());
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult SetPinned(int groupId, bool pinned)
        {
            if (!_groupChatService.TrySetPinned(groupId, pinned, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        public IActionResult SetMuted(int groupId, bool muted)
        {
            if (!_groupChatService.TrySetMuted(groupId, muted, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 20)]
        public IActionResult Send([FromBody] GroupChatSendRequest req)
        {
            if (!_groupChatService.TrySend(req.GroupId, req.Content,
                req.QuoteType, req.QuoteTargetId,
                out GroupChatMessageItem? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 12)]
        public IActionResult SendAttachment([FromForm] GroupChatAttachmentSendRequest req)
        {
            if (req.File is null)
                return this.ApiFailedResp("请选择要发送的图片或文件");
            using var stream = req.File.OpenReadStream();
            if (!_groupChatService.TrySendAttachment(
                req.GroupId,
                req.Content,
                req.File.FileName,
                req.File.Length,
                stream,
                req.QuoteType,
                req.QuoteTargetId,
                out GroupChatMessageItem? result,
                out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        public IActionResult Attachment(int messageId)
        {
            if (!_groupChatService.TryReadAttachment(messageId,
                out GroupChatAttachmentReadResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return File(result!.Stream, result.MimeType, result.DownloadName);
        }

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult Reaction([FromBody] GroupChatReactionRequest req)
        {
            if (!_groupChatService.TryToggleReaction(req.MessageId, req.EmojiKey,
                out var result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [UserTypeRestricted]
        public IActionResult Reactors(int messageId, string? emojiKey)
            => this.ApiResp(_groupChatService.GetReactors(messageId, emojiKey));

        [UserTypeRestricted]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 30)]
        public IActionResult Presence([FromBody] GroupChatPresenceRequest req)
        {
            if (!_groupChatService.TryReportPresence(req.GroupId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(true);
        }

        [UserTypeRestricted]
        public IActionResult OnlineMembers(int groupId)
        {
            var result = _groupChatService.GetOnlineMembers(groupId, out string? errmsg);
            if (result is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [HttpDelete]
        [UserTypeRestricted]
        public IActionResult Delete(int messageId)
            => this.ApiFailedResp("聊天记录消息不可删除，以保留完整记录");

        public class GroupChatSendRequest
        {
            public int GroupId { get; set; }
            public string? Content { get; set; }
            public ChatQuoteType QuoteType { get; set; }
            public int QuoteTargetId { get; set; }
        }

        public class GroupChatAttachmentSendRequest
        {
            public int GroupId { get; set; }
            public string? Content { get; set; }
            public ChatQuoteType QuoteType { get; set; }
            public int QuoteTargetId { get; set; }
            public IFormFile? File { get; set; }
        }

        public class GroupChatReactionRequest
        {
            public int MessageId { get; set; }
            public string? EmojiKey { get; set; }
        }

        public class GroupChatPresenceRequest
        {
            public int GroupId { get; set; }
        }
    }
}
