using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Identities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class AdminQueryController(AdminQueryService adminQueryService, DailyLogService dailyLogService) : Controller
    {
        private readonly AdminQueryService _adminQueryService = adminQueryService;
        private readonly DailyLogService _dailyLogService = dailyLogService;

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult QueryUser(int id)
        {
            var res = _adminQueryService.QueryUser(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult QueryGroup(int id)
        {
            var res = _adminQueryService.QueryGroup(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult RemindWiki([FromBody] WikiRemindRequest req)
        {
            if (!_adminQueryService.RemindWiki(req.WikiId, req.Content, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class WikiRemindRequest
        {
            public int WikiId { get; set; }
            public string? Content { get; set; }
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult DailyLog(string? date)
        {
            DateTime day = DateTime.Today;
            if (!string.IsNullOrWhiteSpace(date) && DateTime.TryParse(date, out var parsed))
                day = parsed.Date;
            return this.ApiResp(_dailyLogService.List(day));
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult QueryMaterial(int id)
        {
            var res = _adminQueryService.QueryMaterial(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult QueryFile(int id)
        {
            var res = _adminQueryService.QueryFile(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult QueryWiki(int id)
        {
            var res = _adminQueryService.QueryWiki(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }
    }
}
