using FCloud3.Services.Etc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FCloud3.App.Services.Authentication
{
    /// <summary>
    /// 拦截全站退出登录之前签发的 JWT，返回 401 让前端清掉登录状态
    /// </summary>
    public class GlobalLogoutMiddleware(RequestDelegate next)
    {
        public async Task Invoke(HttpContext context)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var issuedAtMsClaim = context.User.Claims.FirstOrDefault(x => x.Type == "loginAtMs");
                long issuedAtMs = 0;
                if (issuedAtMsClaim is not null)
                    long.TryParse(issuedAtMsClaim.Value, out issuedAtMs);
                if (issuedAtMs <= 0)
                {
                    var nbfClaim = context.User.Claims.FirstOrDefault(x => x.Type == JwtRegisteredClaimNames.Nbf);
                    if (nbfClaim is not null && long.TryParse(nbfClaim.Value, out long nbf))
                        issuedAtMs = nbf * 1000;
                }
                if (issuedAtMs > 0 && GlobalLogoutService.IsTokenRevokedAt(issuedAtMs))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync("{\"success\":false,\"code\":401,\"errmsg\":\"所有用户已退出登录，请重新登录\"}");
                    return;
                }
                var userIdClaim = context.User.Claims.FirstOrDefault(x => x.Type.Contains(Microsoft.IdentityModel.JsonWebTokens.JwtRegisteredClaimNames.NameId));
                if (userIdClaim is not null && int.TryParse(userIdClaim.Value, out int userId)
                    && LoginRestrictionService.IsTokenRevoked(userId, issuedAtMs))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync("{\"success\":false,\"code\":401,\"errmsg\":\"该账号已被限制登录，请联系管理员\"}");
                    return;
                }
                if (userIdClaim is not null && int.TryParse(userIdClaim.Value, out int pwdUserId)
                    && PasswordRevokeService.IsTokenRevoked(pwdUserId, issuedAtMs))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync("{\"success\":false,\"code\":401,\"errmsg\":\"密码已修改，请重新登录\"}");
                    return;
                }
                if (userIdClaim is not null && int.TryParse(userIdClaim.Value, out int sessionUserId)
                    && UserSessionRevokeService.IsTokenRevoked(sessionUserId, issuedAtMs))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync("{\"success\":false,\"code\":401,\"errmsg\":\"该账号已退出全部登录设备，请重新登录\"}");
                    return;
                }
            }
            await next(context);
        }
    }
}
