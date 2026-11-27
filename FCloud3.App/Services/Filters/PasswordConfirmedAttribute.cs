using FCloud3.App.Models.COM;
using FCloud3.App.Services.Utils;
using FCloud3.Services.Identities;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FCloud3.App.Services.Filters
{
    /// <summary>
    /// 高危操作前要求携带 verifyPwd 参数并核对当前用户密码
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public class PasswordConfirmedAttribute : Attribute, IFilterFactory
    {
        public bool IsReusable => false;
        public IFilterMetadata CreateInstance(IServiceProvider serviceProvider)
        {
            return serviceProvider.GetRequiredService<PasswordConfirmedFilter>();
        }

        public class PasswordConfirmedFilter(
            UserService userService,
            HttpUserInfoService userInfo) : IAsyncActionFilter
        {
            public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
            {
                var request = context.HttpContext.Request;
                string? pwd = null;
                if (request.HasFormContentType)
                {
                    var form = await request.ReadFormAsync();
                    pwd = form["verifyPwd"];
                }
                pwd ??= request.Query["verifyPwd"];
                if (string.IsNullOrEmpty(pwd))
                {
                    context.Result = new ApiResponse(null, false, "请先完成密码或邮箱验证码验证").BuildResult();
                    return;
                }
                if (!userService.VerifyPwd(userInfo.Id, pwd, out string? errmsg))
                {
                    context.Result = new ApiResponse(null, false, errmsg).BuildResult();
                    return;
                }
                await next();
            }
        }
    }
}
