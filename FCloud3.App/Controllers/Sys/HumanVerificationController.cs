using FCloud3.App.Services.Verification;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Sys
{
    /// <summary>
    /// 按 IP 的人机验证接口。Status/Challenge/Verify 均不要求登录。
    /// </summary>
    public class HumanVerificationController(HumanVerificationService service) : Controller
    {
        private const string UnknownIp = "unknown";

        public IActionResult Status()
        {
            NoStore();
            var status = service.GetStatus(ClientIp());
            return this.ApiResp(status);
        }

        [ActionName("Challenge")]
        public IActionResult CreateChallenge()
        {
            NoStore();
            var result = service.IssueChallenge(ClientIp());
            if (!result.success)
                return this.ApiFailedResp(result.errmsg);
            return this.ApiResp(result.challenge);
        }

        [HttpPost]
        public IActionResult Verify(string? token, string? answer, string? selected)
        {
            NoStore();
            var result = service.Verify(ClientIp(), token, answer, selected);
            if (!result.success)
                return this.ApiFailedResp(result.errmsg);
            return this.ApiResp(result.status);
        }

        private void NoStore()
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        }

        private string ClientIp()
        {
            var ip = HttpContext.Connection.RemoteIpAddress;
            if (ip is null)
                return UnknownIp;
            if (ip.IsIPv4MappedToIPv6)
                ip = ip.MapToIPv4();
            return ip.ToString();
        }
    }
}
