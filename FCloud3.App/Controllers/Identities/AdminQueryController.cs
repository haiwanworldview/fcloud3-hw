using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Identities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class AdminQueryController(AdminQueryService adminQueryService) : Controller
    {
        private readonly AdminQueryService _adminQueryService = adminQueryService;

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
        public IActionResult QueryWiki(int id)
        {
            var res = _adminQueryService.QueryWiki(id, out string? errmsg);
            if (res is null)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp(res);
        }
    }
}
