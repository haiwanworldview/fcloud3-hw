using Microsoft.IdentityModel.JsonWebTokens;

namespace FCloud3.App.Services
{
    /// <summary>每个已登录请求都刷新一次在线状态，让"在线"跟随实际使用</summary>
    public class OnlinePresenceMiddleware(RequestDelegate next, OnlinePresenceTracker tracker)
    {
        private readonly RequestDelegate _next = next;
        private readonly OnlinePresenceTracker _tracker = tracker;

        public async Task InvokeAsync(HttpContext context)
        {
            var idClaim = context.User?.Claims
                .FirstOrDefault(x => x.Type.Contains(JwtRegisteredClaimNames.NameId));
            if (idClaim is not null && int.TryParse(idClaim.Value, out int userId))
                _tracker.Touch(userId);
            await _next(context);
        }
    }
}
