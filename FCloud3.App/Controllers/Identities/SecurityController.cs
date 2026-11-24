using FCloud3.App.Services.Filters;
using FCloud3.Entities.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class SecurityController : Controller
    {
        [Authorize]
        [UserTypeRestricted(UserType.SuperAdmin)]
        [PasswordConfirmed]
        public IActionResult LogoutAll()
        {
            GlobalLogoutService.LogoutAll();
            return this.ApiResp();
        }
    }
}
