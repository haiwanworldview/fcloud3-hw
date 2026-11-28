using FCloud3.App.Services.Utils;
using FCloud3.App.Services.Verification;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Sys
{
    /// <summary>
    /// 按 IP 的人机验证接口。Status/Challenge/Verify 均不要求登录。
    /// </summary>
    public class HumanVerificationController(HumanVerificationService service, HttpUserInfoService userInfo) : Controller
    {
        public IActionResult Status()
        {
            NoStore();
            var status = service.GetStatus(HumanVerificationService.ResolveClientIp(HttpContext));
            return this.ApiResp(status);
        }

        [ActionName("Challenge")]
        public IActionResult CreateChallenge()
        {
            NoStore();
            var result = service.IssueChallenge(HumanVerificationService.ResolveClientIp(HttpContext));
            if (!result.success)
                return this.ApiFailedResp(result.errmsg);
            return this.ApiResp(result.challenge);
        }

        [HttpPost]
        public IActionResult Verify(string? token, string? answer, string? selected, string? operation)
        {
            NoStore();
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            var result = service.Verify(ip, token, answer, selected);
            if (!result.success)
            {
                var userState = userInfo.Id > 0
                    ? $"已登录：{((string.IsNullOrWhiteSpace(userInfo.Name)) ? $"用户ID:{userInfo.Id}" : userInfo.Name)}（用户ID:{userInfo.Id}）"
                    : "未登录";
                if (!string.IsNullOrWhiteSpace(result.challengeType))
                    HumanVerificationFailureLogService.Record(ip, operation, userState, result.challengeType);
                return this.ApiFailedResp(result.errmsg);
            }
            return this.ApiResp(new
            {
                required = result.status?.required ?? false,
                remainingSeconds = result.status?.remainingSeconds ?? 0,
                ticket = result.ticket
            });
        }

        private void NoStore()
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        }

    }
}
