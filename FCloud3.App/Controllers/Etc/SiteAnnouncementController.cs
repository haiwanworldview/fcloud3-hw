using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Messages;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class SiteAnnouncementController(HttpUserInfoService userInfo, OpRecordRepo opRecordRepo) : Controller
    {
        private readonly HttpUserInfoService _userInfo = userInfo;
        private readonly OpRecordRepo _opRecordRepo = opRecordRepo;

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
            _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.SiteAnnouncement, 1, 0,
                $"保存全屏公告：{startDate} 至 {endDate}；内容：{content}；链接：{(string.IsNullOrWhiteSpace(link) ? "无" : link)}");
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Clear()
        {
            var old = SiteAnnouncementService.ReadAll();
            if (!SiteAnnouncementService.Clear(out string? errmsg))
                return this.ApiFailedResp(errmsg);
            if (old is not null)
                _opRecordRepo.Record(OpRecordOpType.Remove, OpRecordTargetType.SiteAnnouncement, 1, 0,
                    $"清除全屏公告：原内容：{old.Content}；原时间：{old.StartDate} 至 {old.EndDate}");
            return this.ApiResp();
        }
    }
}
