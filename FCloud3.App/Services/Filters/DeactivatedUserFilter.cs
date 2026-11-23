using FCloud3.App.Models.COM;
using FCloud3.App.Services.Utils;
using FCloud3.Repos.Identities;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FCloud3.App.Services.Filters
{
    /// <summary>
    /// 已注销账户的令牌仍然可以解析出用户Id，这里统一拦截，禁止其进行任何操作
    /// </summary>
    public class DeactivatedUserFilter(
        UserRepo userRepo,
        HttpUserIdProvider userIdProvider) : IAsyncAuthorizationFilter
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            int uid = userIdProvider.Get();
            if (uid > 0 && userRepo.CachedItemById(uid) is null)
            {
                context.Result = new ApiResponse(null, false, "该账户已注销，无法进行此操作",
                    ApiResponseCodes.NoTourist).BuildResult();
            }
            return Task.CompletedTask;
        }
    }
}
