using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class SiteAnnouncementController(HttpUserInfoService userInfo) : Controller
    {
        private readonly HttpUserInfoService _userInfo = userInfo;

        /// <summary>
        /// 获取当前生效的首页全屏通知（所有人可读，未生效时返回 null）
        /// </summary>
        public IActionResult Get()
        {
            return this.ApiResp(SiteAnnouncementService.Active());
        }

        /// <summary>
        /// 查看已保存的通知配置（管理端）
        /// </summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Saved()
        {
            return this.ApiResp(SiteAnnouncementService.ReadAll());
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Set(string startDate, string endDate, string content, string link)
        {
            if (!SiteAnnouncementService.Set(startDate, endDate, content, link, _userInfo.Id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Clear()
        {
            if (!SiteAnnouncementService.Clear(out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }
    }
}
