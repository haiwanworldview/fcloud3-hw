using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Identities
{
    public class SecurityController(UserRepo userRepo, HttpUserInfoService userInfo) : Controller
    {
        [Authorize]
        [UserTypeRestricted(UserType.SuperAdmin)]
        [PasswordConfirmed]
        public IActionResult LogoutAll()
        {
            GlobalLogoutService.LogoutAll();
            SecurityActionLogService.RecordLogoutAll(userInfo.Id, userInfo.Name);
            return this.ApiResp();
        }

        /// <summary>
        /// 退出指定账号的全部设备登录态；target 为空表示退出本人。
        /// 退出他人账号需要管理及以上身份。
        /// </summary>
        [Authorize]
        [PasswordConfirmed]
        public IActionResult ForceLogout(string? target)
        {
            var trimmed = (target ?? "").Trim();
            User? targetUser;
            if (trimmed.Length == 0)
            {
                targetUser = userRepo.All.FirstOrDefault(x => x.Id == userInfo.Id && !x.Deleted);
            }
            else
            {
                targetUser = ResolveUser(trimmed, out string? errmsg);
                if (targetUser is null)
                    return this.ApiFailedResp(errmsg);
            }
            if (targetUser is null)
                return this.ApiFailedResp("找不到指定用户");
            bool targetingSelf = targetUser.Id == userInfo.Id;
            if (!targetingSelf && userInfo.Type < UserType.Admin)
                return this.ApiFailedResp("需要管理及以上身份才能退出其他用户");
            UserSessionRevokeService.Revoke(targetUser.Id);
            SecurityActionLogService.RecordForceLogout(userInfo.Id, userInfo.Name, targetUser.Id, targetUser.Name);
            return this.ApiResp(new { targetUser.Id, targetUser.Name });
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult ListLoginRestrictions()
        {
            return this.ApiResp(LoginRestrictionService.ListActive());
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult RestrictLogin(string? target)
        {
            var user = ResolveUser(target, out string? errmsg);
            if (user is null)
                return this.ApiFailedResp(errmsg);
            if (user.Id == userInfo.Id)
                return this.ApiFailedResp("不能限制当前登录账号");
            if (!LoginRestrictionService.Restrict(user.Id, user.Name ?? "", userInfo.Id, userInfo.Name, out errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordRestrict(userInfo.Id, userInfo.Name, user.Id, user.Name);
            return this.ApiResp(new { user.Id, user.Name });
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        [PasswordConfirmed]
        public IActionResult UnrestrictLogin(string? target)
        {
            var user = ResolveUser(target, out string? errmsg);
            if (user is null)
                return this.ApiFailedResp(errmsg);
            if (!LoginRestrictionService.Unrestrict(user.Id, out errmsg))
                return this.ApiFailedResp(errmsg);
            SecurityActionLogService.RecordUnrestrict(userInfo.Id, userInfo.Name, user.Id, user.Name);
            return this.ApiResp(new { user.Id, user.Name });
        }

        private User? ResolveUser(string? target, out string? errmsg)
        {
            target = (target ?? "").Trim();
            if (target.Length == 0)
            {
                errmsg = "请输入目标用户ID或用户名";
                return null;
            }
            User? user = null;
            if (int.TryParse(target, out int id))
            {
                user = userRepo.All.FirstOrDefault(x => x.Id == id && !x.Deleted);
            }
            if (user is null && !target.All(char.IsDigit))
            {
                user = userRepo.All.FirstOrDefault(x => x.Name == target && !x.Deleted);
            }
            if (user is null)
            {
                errmsg = "找不到指定用户";
                return null;
            }
            errmsg = null;
            return user;
        }
    }
}
