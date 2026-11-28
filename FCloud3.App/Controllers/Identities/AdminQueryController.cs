using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Services.Etc;
using FCloud3.Entities.Identities;
using FCloud3.Services.Identities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class AdminQueryController(AdminQueryService adminQueryService, DailyLogService dailyLogService, HttpUserInfoService userInfo) : Controller
    {
        private readonly AdminQueryService _adminQueryService = adminQueryService;
        private readonly DailyLogService _dailyLogService = dailyLogService;
        private readonly HttpUserInfoService _userInfo = userInfo;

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
        public IActionResult HumanVerificationFailures(int take = 200)
        {
            return this.ApiResp(HumanVerificationFailureLogService.List(take));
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
        [PasswordConfirmed]
        public IActionResult ResetUserPwd(int id, string? pwd)
        {
            if (!_adminQueryService.AdminResetUserPwd(id, pwd, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult RenameUser(int id, string? name)
        {
            if (!_adminQueryService.AdminRenameUser(id, name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetUserType(int id, int type)
        {
            if (!Enum.IsDefined(typeof(UserType), type))
                return this.ApiFailedResp("用户等级无效");
            if (!_adminQueryService.AdminSetUserType(id, (UserType)type, _userInfo.Type, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetWikiSealed(int id, bool sealedFlag)
        {
            if (!_adminQueryService.AdminSetWikiSealed(id, sealedFlag, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult RenameWiki(int id, string? title)
        {
            if (!_adminQueryService.AdminSetWikiTitle(id, title, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetWikiUrlPath(int id, string? urlPathName)
        {
            if (!_adminQueryService.AdminSetWikiUrlPath(id, urlPathName, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetMaterialHidden(int id, bool hidden)
        {
            if (!_adminQueryService.AdminSetMaterialHidden(id, hidden, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult DeleteMaterial(int id)
        {
            if (!_adminQueryService.AdminDeleteMaterial(id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetFileHidden(int id, bool hidden)
        {
            if (!_adminQueryService.AdminSetFileHidden(id, hidden, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult DeleteFile(int id)
        {
            if (!_adminQueryService.AdminDeleteFile(id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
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
