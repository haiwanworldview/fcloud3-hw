using FCloud3.App.Services.Filters;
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
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 20)]
        public IActionResult Send([FromBody] GroupChatSendRequest req)
        {
            if (!_groupChatService.TrySend(req.GroupId, req.Content,
                out GroupChatMessageItem? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        public class GroupChatSendRequest
        {
            public int GroupId { get; set; }
            public string? Content { get; set; }
        }
    }
}
