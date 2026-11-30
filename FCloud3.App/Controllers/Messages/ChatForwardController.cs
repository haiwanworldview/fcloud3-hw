
using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    [Authorize]
    public class ChatForwardController(ChatForwardService service) : Controller
    {
        [HttpPost]
        [UserTypeRestricted(UserType.Member)]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 20)]
        public IActionResult Forward(ChatForwardSourceKind sourceKind, int sourceMessageId,
            ChatForwardTargetKind targetKind, int targetId)
        {
            if (!service.TryForward(sourceKind, sourceMessageId, targetKind, targetId,
                    out ChatForwardResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }
    }
}
