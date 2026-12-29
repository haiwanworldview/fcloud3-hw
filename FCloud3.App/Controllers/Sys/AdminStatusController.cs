using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Services.Etc;
using FCloud3.Services.Sys;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Sys
{
    /// <summary>
    /// 后台站点状态：版本信息与流量统计。
    /// 开放级别可配置，管理 / 超管 / 站长始终可访问。
    /// </summary>
    public class AdminStatusController(TrafficStatService statService, HttpUserInfoService userInfo) : Controller
    {
        private readonly HttpUserInfoService _userInfo = userInfo;

        /// <summary>查询当前状态页开放级别（级别本身不敏感，供前端门禁文案判断）。</summary>
        public IActionResult Access()
        {
            var s = AdminStatusAccessService.Read();
            return this.ApiResp(new { level = s.Level, updated = s.Updated, updatedByName = s.UpdatedByName });
        }

        public IActionResult Status(string? range)
        {
            if (!AdminStatusAccessService.IsAllowed(_userInfo.Id, _userInfo.Type))
                return this.ApiFailedResp("无权访问站点状态");
            var result = statService.GetStatus(range);
            return this.ApiResp(result);
        }

        /// <summary>按精确到秒的时间点查询当时的请求信息（moment 格式 yyyy-MM-ddTHH:mm:ss，可空表示最近一条）。</summary>
        public IActionResult AtMoment(string? moment, int? window)
        {
            if (!AdminStatusAccessService.IsAllowed(_userInfo.Id, _userInfo.Type))
                return this.ApiFailedResp("无权访问站点状态");
            var result = statService.GetAtMoment(moment, window);
            return this.ApiResp(result);
        }

        /// <summary>调整状态页开放级别（仅管理及以上，需高危确认）。</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        [HttpPost]
        public IActionResult SaveAccess(int level)
        {
            if (!AdminStatusAccessService.Save(level, _userInfo.Id, _userInfo.Name, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            var setting = AdminStatusAccessService.Read();
            var levelEnum = (AdminStatusAccessLevel)setting.Level;
            SecurityActionLogService.RecordAdminStatusAccess(_userInfo.Id, _userInfo.Name,
                AdminStatusAccessService.Describe(levelEnum),
                $"站点状态页开放级别调整为：{AdminStatusAccessService.Describe(levelEnum)}");
            return this.ApiResp(new { level = setting.Level });
        }
    }
}
