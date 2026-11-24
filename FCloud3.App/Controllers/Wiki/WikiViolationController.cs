using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Wiki;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Wiki
{
    public class WikiViolationController(WikiViolationService violationService) : Controller
    {
        private readonly WikiViolationService _violationService = violationService;

        /// <summary>词条违规状态（公开，进入词条的所有人都会读取）</summary>
        public IActionResult Get(int wikiId)
        {
            var res = _violationService.GetView(wikiId);
            return this.ApiResp(res);
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Set([FromBody] SetRequest req)
        {
            if (!_violationService.Set(req.WikiId, req.Clause, req.Description, req.Hours, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Answer([FromBody] AnswerRequest req)
        {
            if (!_violationService.Answer(req.NotificationId, req.Accept, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult List()
        {
            return this.ApiResp(_violationService.ListActive());
        }

        public class SetRequest
        {
            public int WikiId { get; set; }
            public string? Clause { get; set; }
            public string? Description { get; set; }
            public int Hours { get; set; }
        }

        public class AnswerRequest
        {
            public int NotificationId { get; set; }
            public bool Accept { get; set; }
        }
    }
}
