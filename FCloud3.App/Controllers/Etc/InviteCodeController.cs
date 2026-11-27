using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class InviteCodeController(HttpUserInfoService userInfo) : Controller
    {
        private readonly HttpUserInfoService _userInfo = userInfo;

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
            if (!InviteCodeService.Create(code, expireDate, _userInfo.Id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult Delete(int id)
        {
            if (!InviteCodeService.Delete(id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }
    }
}
