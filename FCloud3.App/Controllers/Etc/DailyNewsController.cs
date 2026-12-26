using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class DailyNewsController(
        DailyNewsService service,
        HttpUserInfoService httpUserInfoService) : Controller
    {
        private readonly DailyNewsService _service = service;
        private readonly HttpUserInfoService _httpUserInfoService = httpUserInfoService;

        /// <summary>获取每日新闻配置（公开，未设置返回 null）</summary>
        public IActionResult Get()
        {
            return this.ApiResp(_service.Get());
        }

        /// <summary>保存每日新闻配置（管理及以上）</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Save([FromBody] DailyNewsSaveRequest req)
        {
            if (!_service.Save(req, _httpUserInfoService.Id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>编辑页大事件选图列表（管理及以上）</summary>
        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Images()
        {
            return this.ApiResp(_service.GetImagesForEdit());
        }
    }
}
