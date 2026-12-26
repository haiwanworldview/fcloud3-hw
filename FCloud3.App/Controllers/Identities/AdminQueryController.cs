using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Services.Etc;
using FCloud3.Entities.Identities;
using FCloud3.Services.Identities;
using FCloud3.Services.Messages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class AdminQueryController(AdminQueryService adminQueryService, DailyLogService dailyLogService, EmailSettingsService emailSettingsService, AdminChatLogService adminChatLogService, HttpUserInfoService userInfo) : Controller
    {
        private readonly AdminQueryService _adminQueryService = adminQueryService;
        private readonly DailyLogService _dailyLogService = dailyLogService;
        private readonly EmailSettingsService _emailSettingsService = emailSettingsService;
        private readonly AdminChatLogService _adminChatLogService = adminChatLogService;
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

        /// <summary>
        /// 查看人机验证当前完整配置（管理端）
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult HumanVerificationSetting()
        {
            return this.ApiResp(HumanVerificationSettingService.Read());
        }

        /// <summary>
        /// 保存当前配置并使用（全量开关 + 身份/类型/情况勾选 + 单独配置）
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SaveHumanVerificationSetting([FromBody] HumanVerificationSettingService.Setting req)
        {
            req ??= new HumanVerificationSettingService.Setting();
            if (!HumanVerificationSettingService.Save(req, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            var current = HumanVerificationSettingService.Read();
            SecurityActionLogService.RecordHumanVerification(_userInfo.Id, _userInfo.Name, req.Enabled,
                HumanVerificationSettingService.Describe(current));
            return this.ApiResp(new { enabled = req.Enabled });
        }

        /// <summary>套用出厂默认预设</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult UseHumanVerificationDefault()
        {
            if (!HumanVerificationSettingService.UseDefaultPreset(_userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            var current = HumanVerificationSettingService.Read();
            SecurityActionLogService.RecordHumanVerificationSub(_userInfo.Id, _userInfo.Name, "恢复默认预设",
                HumanVerificationSettingService.Describe(current));
            return this.ApiResp();
        }

        /// <summary>把当前勾选状态保存为命名预设（重名覆盖）</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SaveHumanVerificationPreset([FromBody] HumanVerificationSettingService.Preset req)
        {
            req ??= new HumanVerificationSettingService.Preset();
            if (!HumanVerificationSettingService.SavePreset(req.Name, req.Identities, req.Types, req.Operations,
                    _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordHumanVerificationSub(_userInfo.Id, _userInfo.Name, "保存预设",
                HumanVerificationSettingService.DescribePreset(req));
            return this.ApiResp();
        }

        /// <summary>套用指定命名预设</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult UseHumanVerificationPreset(string name)
        {
            if (!HumanVerificationSettingService.UsePreset(name, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordHumanVerificationSub(_userInfo.Id, _userInfo.Name, "套用预设",
                $"套用预设「{(name ?? "").Trim()}」");
            return this.ApiResp();
        }

        /// <summary>写入或更新一条单独配置（按用户 / 等级）</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SaveHumanVerificationOverride([FromBody] HumanVerificationSettingService.Override req)
        {
            req ??= new HumanVerificationSettingService.Override();
            if (!HumanVerificationSettingService.SaveOverride(req, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordHumanVerificationSub(_userInfo.Id, _userInfo.Name, "保存单独配置",
                HumanVerificationSettingService.DescribeOverride(req));
            return this.ApiResp();
        }

        /// <summary>
        /// 启用或禁用人机验证（旧版总开关，保留兼容）。
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SetHumanVerificationEnabled(bool enabled)
        {
            if (!HumanVerificationSettingService.SetEnabled(enabled, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            var current = HumanVerificationSettingService.Read();
            SecurityActionLogService.RecordHumanVerification(_userInfo.Id, _userInfo.Name, enabled,
                HumanVerificationSettingService.Describe(current));
            return this.ApiResp(new { enabled });
        }

        /// <summary>
        /// 查看邮件服务配置（管理端）。密码只返回是否已设置，不回传明文。
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult EmailSettings()
        {
            return this.ApiResp(_emailSettingsService.GetView());
        }

        /// <summary>
        /// 保存邮件服务配置。授权码留空表示保持原值。
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult SaveEmailSettings(
            bool enabled,
            string? smtpHost,
            int smtpPort,
            bool enableSsl,
            string? userName,
            string? password,
            string? fromAddress,
            string? fromDisplayName)
        {
            var input = new EmailSettingsService.SaveInput
            {
                Enabled = enabled,
                SmtpHost = smtpHost,
                SmtpPort = smtpPort,
                EnableSsl = enableSsl,
                UserName = userName,
                FromAddress = fromAddress,
                FromDisplayName = fromDisplayName
            };
            if (!_emailSettingsService.Save(input, password, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordEmailSettings(_userInfo.Id, _userInfo.Name, enabled,
                smtpHost?.Trim(), fromAddress?.Trim());
            return this.ApiResp(_emailSettingsService.GetView());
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

        /// <summary>
        /// 链接查询：从站内链接解析出对象类型与 ID，前端再按 ID 查询
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult ResolveLink(string? link)
        {
            var res = _adminQueryService.ResolveLink(link, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        /// <summary>
        /// 名称模糊搜索：返回候选对象（类型 + ID + 名称），前端再按 ID 查询详情
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult SearchByName(string? keyword)
        {
            var res = _adminQueryService.SearchByName(keyword, out string? errmsg);
            if (res.Count == 0)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        /// <summary>
        /// 站长只读查看两个用户之间的全部私聊记录。date 为空表示不限日期。
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.StationMaster)]
        public IActionResult PrivateChatLog(string? user1, string? user2, string? date, int skip = 0)
        {
            var res = _adminChatLogService.QueryPrivate(user1, user2, date, skip, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }

        /// <summary>
        /// 站长只读查看指定用户组的全部群聊记录。date 为空表示不限日期。
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.StationMaster)]
        public IActionResult GroupChatLog(string? group, string? date, int skip = 0)
        {
            var res = _adminChatLogService.QueryGroup(group, date, skip, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }
    }
}
