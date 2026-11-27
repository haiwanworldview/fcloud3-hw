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
    public class InviteCodeController(HttpUserInfoService userInfo, OpRecordRepo opRecordRepo) : Controller
    {
        private readonly HttpUserInfoService _userInfo = userInfo;
        private readonly OpRecordRepo _opRecordRepo = opRecordRepo;

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult List()
        {
            return this.ApiResp(InviteCodeService.List());
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Create(string? code, string? expireDate)
        {
            if (!InviteCodeService.Create(code, expireDate, _userInfo.Id, out var created, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            if (created is not null)
            {
                _opRecordRepo.Record(OpRecordOpType.Create, OpRecordTargetType.InviteCode, created.Id, 0,
                    $"邀请码 {created.Code}；有效期：{ExpireText(created.ExpireDate)}");
            }
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Update(int id, string? code, string? expireDate)
        {
            if (!InviteCodeService.Update(id, code, expireDate, out var before, out var after, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            if (before is not null && after is not null)
            {
                _opRecordRepo.Record(OpRecordOpType.Edit, OpRecordTargetType.InviteCode, after.Id, 0,
                    $"邀请码 {after.Code}；原邀请码：{before.Code}；有效期：{ExpireText(after.ExpireDate)}；原有效期：{ExpireText(before.ExpireDate)}");
            }
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Delete(int id)
        {
            if (!InviteCodeService.Delete(id, out var removed, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            if (removed is not null)
            {
                _opRecordRepo.Record(OpRecordOpType.Remove, OpRecordTargetType.InviteCode, removed.Id, 0,
                    $"邀请码 {removed.Code}；有效期：{ExpireText(removed.ExpireDate)}");
            }
            return this.ApiResp();
        }

        private static string ExpireText(string? expireDate)
            => expireDate is null ? "永久有效" : $"至 {expireDate}";
    }
}
