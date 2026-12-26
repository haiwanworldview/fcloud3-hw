using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FCloud3.App.Services.Utils;
using FCloud3.App.Services.Verification;
using FCloud3.Services.Identities;
using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace FCloud3.App.Controllers.Identities
{
    public class AuthController : Controller
    {
        private readonly UserService _userService;
        private readonly HttpUserInfoService _userInfo;
        private readonly IConfiguration _config;
        private readonly ILogger<AuthController> _logger;
        private readonly HumanVerificationService _humanVerification;

        public AuthController(
            UserService userService,
            HttpUserInfoService userInfo,
            IConfiguration config,
            ILogger<AuthController> logger,
            HumanVerificationService humanVerification)
        {
            _userService = userService;
            _userInfo = userInfo;
            _config = config;
            _logger = logger;
            _humanVerification = humanVerification;
        }
        public IActionResult Login(string? userName, string? password, int expHours, string? humanVerificationTicket)
        {
            _logger.LogInformation("登录请求：{userName}",userName);

            if (userName is null || password is null)
                return this.ApiFailedResp("请填写用户名和密码");
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            if (_humanVerification.IsOperationRequired(HumanVerificationService.OpLogin, 0, 0))
            {
                if (!_humanVerification.ConsumeTicket(ip, humanVerificationTicket, out string? verifyErr))
                    return this.ApiFailedResp(verifyErr);
            }
            var u = _userService.TryMatchLoginPwd(userName, password, out string? errmsg);
            if (u is null)
                return this.ApiFailedResp(errmsg);
            if (LoginRestrictionService.IsRestricted(u.Id))
                return this.ApiFailedResp("该账号已被限制登录，请联系管理员");

            string domain = _config["Jwt:Domain"] ?? throw new Exception("未找到配置项Jwt:Domain");
            string secret = _config["Jwt:SecretKey"] ?? throw new Exception("未找到配置项Jwt:SecretKey");

            expHours = Math.Clamp(expHours, 3, 24 * 365);
            var claims = new[]
            {
                    new Claim (JwtRegisteredClaimNames.Nbf,$"{new DateTimeOffset(DateTime.Now).ToUnixTimeSeconds()}") ,
                    new Claim (JwtRegisteredClaimNames.Exp,$"{new DateTimeOffset(DateTime.Now.AddHours(expHours)).ToUnixTimeSeconds()}"),
                    new Claim (JwtRegisteredClaimNames.NameId, u.Id.ToString()),
                    new Claim ("loginAtMs", $"{new DateTimeOffset(DateTime.Now).ToUnixTimeMilliseconds()}")
            };
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var token = new JwtSecurityToken(
                issuer: domain,
                audience: domain,
                claims: claims,
                expires: DateTime.Now.AddHours(expHours),
                signingCredentials: creds
            );

            string tokenStr = new JwtSecurityTokenHandler().WriteToken(token);
            _logger.LogInformation("[{userId}]{userName}登录成功",u.Id, userName);
            return this.ApiResp(new { token = tokenStr });
        }
        public IActionResult IdentityTest()
        {
            return this.ApiResp(_userInfo);
        }
    }
}
