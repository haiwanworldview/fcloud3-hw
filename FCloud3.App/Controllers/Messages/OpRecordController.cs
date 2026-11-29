using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Messages
{
    public class OpRecordController : Controller
    {
        private readonly OpRecordService _opRecordService;
        private readonly RecentActivityAccessService _recentActivityAccessService;
        public OpRecordController(
            OpRecordService opRecordService,
            RecentActivityAccessService recentActivityAccessService)
        {
            _opRecordService = opRecordService;
            _recentActivityAccessService = recentActivityAccessService;
        }

        public IActionResult Get([FromBody]OpRecordGetRequest req)
        {
            return this.ApiResp(_opRecordService.Get(req.Skip, req.User));
        }

        public IActionResult GetRecordsOfWiki(int wikiId)
        {
            return this.ApiResp(_opRecordService.GetRecordsOfWiki(wikiId));
        }

        [Authorize]
        public IActionResult RequestView(int userId)
        {
            if (!_recentActivityAccessService.Request(userId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        public IActionResult AnswerViewRequest(int notificationId, bool accept)
        {
            if (!_recentActivityAccessService.Answer(notificationId, accept, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class OpRecordGetRequest
        {
            public int Skip { get; set; }
            public int User { get; set; }
        }
    }
}
