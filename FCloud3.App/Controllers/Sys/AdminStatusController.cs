using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Sys;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Sys
{
    /// <summary>
    /// 后台站点状态：版本信息与流量统计。
    /// </summary>
    public class AdminStatusController(TrafficStatService statService) : Controller
    {
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Status(string? range)
        {
            var result = statService.GetStatus(range);
            return this.ApiResp(result);
        }
    }
}
