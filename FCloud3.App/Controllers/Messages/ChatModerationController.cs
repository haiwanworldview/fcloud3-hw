using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    [Authorize]
    public class ChatModerationController(ChatModerationService service) : Controller
    {
        [HttpGet]
        [UserTypeRestricted(UserType.Member)]
        public IActionResult Status()
            => this.ApiResp(service.Status());

        [HttpPost]
        [UserTypeRestricted(UserType.Member)]
        [UserActiveOperation]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 10)]
        public IActionResult Report([FromBody] ChatReportRequest req)
        {
            if (!service.TryReport(req.MessageKind, req.MessageId, req.Reason,
                    out int reportId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(reportId);
        }

        [HttpGet]
        [UserTypeRestricted(UserType.SuperAdmin)]
        public IActionResult Reports(ChatReportStatus? status, int skip = 0, int take = 50)
            => this.ApiResp(service.Reports(status, skip, take));

        [HttpPost]
        [UserTypeRestricted(UserType.SuperAdmin)]
        [UserActiveOperation]
        public IActionResult Handle(int reportId, bool valid)
        {
            if (!service.TryHandleReport(reportId, valid,
                    out string? resultText, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(new ChatHandleResult(true, resultText ?? ""));
        }

        [HttpPost]
        [UserTypeRestricted(UserType.StationMaster)]
        [UserActiveOperation]
        public IActionResult DirectMute(string? target, int minutes, string? reason)
        {
            if (!service.TryDirectMute(target, minutes, reason,
                    out ChatDirectMuteResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        [HttpPost]
        [UserTypeRestricted(UserType.StationMaster)]
        [UserActiveOperation]
        public IActionResult Unmute(string? target)
        {
            if (!service.TryUnmute(target,
                    out ChatDirectMuteResult? result, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(result);
        }

        public class ChatReportRequest
        {
            public ChatReportMessageKind MessageKind { get; set; }
            public int MessageId { get; set; }
            public string? Reason { get; set; }
        }

        public class ChatHandleResult(bool success, string message)
        {
            public bool Success { get; set; } = success;
            public string Message { get; set; } = message;
        }
    }
}
