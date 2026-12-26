using FCloud3.App.Models.COM;
using FCloud3.App.Services.Filters;
using FCloud3.App.Services.Utils;
using FCloud3.App.Services.Verification;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Etc.Index;
using FCloud3.Services.Identities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using static FCloud3.Services.Identities.UserService;

namespace FCloud3.App.Controllers.Identities
{
    public class UserController : Controller, IAuthGrantTypeProvidedController
    {
        private readonly UserService _userService;
        private readonly ApplicationService _applicationService;
        private readonly HttpUserInfoService _user;
        private readonly HumanVerificationService _humanVerification;
        private readonly EmailNotifySettingService _emailNotifySettingService;
        public AuthGrantOn AuthGrantOnType => AuthGrantOn.User;

        public UserController(UserService userService, ApplicationService applicationService, HttpUserInfoService user,
            HumanVerificationService humanVerification, EmailNotifySettingService emailNotifySettingService)
        {
            _userService = userService;
            _applicationService = applicationService;
            _user = user;
            _humanVerification = humanVerification;
            _emailNotifySettingService = emailNotifySettingService;
        }

        private const int registerRestrictSecs = 30;
        private static DateTime lastCreateRequest = DateTime.Now.AddSeconds(-registerRestrictSecs*2);
        public IActionResult Create(string? name, string? pwd, string? inviteCode, string? humanVerificationTicket)
        {
            var lastCreatePassed = (int)(DateTime.Now - lastCreateRequest).TotalSeconds;
            if (lastCreatePassed < registerRestrictSecs)
            {
                int wait = registerRestrictSecs - lastCreatePassed;
                return this.ApiFailedResp($"【限流】请等待{wait}秒后重试");
            }
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            if (_humanVerification.IsOperationRequired(HumanVerificationService.OpRegister, 0, 0))
            {
                if (!_humanVerification.ConsumeTicket(ip, humanVerificationTicket, out string? verifyErr))
                    return this.ApiFailedResp(verifyErr);
            }
            if (!_userService.TryCreate(name, pwd, inviteCode, out string? errmsg))
            {
                return this.ApiFailedResp(errmsg);
            }
            lastCreateRequest = DateTime.Now;
            return this.ApiResp();
        }

        public IActionResult Index([FromBody]IndexQuery q)
        {
            //已注销用户仅对管理/超管展示；游客账号仅对管理及以上可见
            var res = _userService.Index(q, _user.Type >= UserType.Admin, _user.Type);
            return this.ApiResp(res);
        }

        /// <summary>
        /// 申请成为会员（所有管理/超管收到通知，仅超管可处理）
        /// </summary>
        [Authorize]
        public IActionResult RequestMember()
        {
            if (!_applicationService.RequestMember(out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 超管处理会员申请
        /// </summary>
        [Authorize]
        public IActionResult AnswerMemberRequest(int notificationId, bool accept)
        {
            if (!_applicationService.AnswerMemberRequest(notificationId, accept, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 当前用户是否有待处理的会员申请
        /// </summary>
        [Authorize]
        public IActionResult MemberApplyState()
        {
            bool pending = _applicationService.HasPendingMemberApply();
            return this.ApiResp(new { Pending = pending });
        }

        /// <summary>
        /// 自助重置密码：发送邮箱验证码（无需登录）
        /// </summary>
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 3)]
        public async Task<IActionResult> SendPasswordResetCode(string? userName, string? email, string? humanVerificationTicket)
        {
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            if (_humanVerification.IsOperationRequired(HumanVerificationService.OpResetPassword, 0, 0))
            {
                if (!_humanVerification.ConsumeTicket(ip, humanVerificationTicket, out string? verifyErr))
                    return this.ApiFailedResp(verifyErr);
            }
            var (ok, errmsg) = await _userService.SendPasswordResetCode(userName, email);
            if (!ok)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 自助重置密码：用户名、绑定邮箱、验证码匹配后重置（无需登录）
        /// </summary>
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 5)]
        public IActionResult ResetPasswordByEmail(string? userName, string? email, string? code, string? newPwd)
        {
            if (!_userService.ResetPasswordByEmail(userName, email, code, newPwd, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        public IActionResult Edit()
        {
            int uid = _user.Id;
            UserComModel? model = _userService.GetById(uid, includeEmail: true);
            if(model is null)
                return this.ApiFailedResp("找不到指定用户");
            return this.ApiResp(model);
        }

        /// <summary>
        /// 发送绑定邮箱验证码
        /// </summary>
        [Authorize]
        public async Task<IActionResult> SendBindEmailCode(string? email, string? humanVerificationTicket)
        {
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            if (_humanVerification.IsOperationRequired(HumanVerificationService.OpSendCode, _user.Id, (int)_user.Type))
            {
                if (!_humanVerification.ConsumeTicket(ip, humanVerificationTicket, out string? verifyErr))
                    return this.ApiFailedResp(verifyErr);
            }
            var (ok, errmsg) = await _userService.SendBindEmailCode(_user.Id, email);
            if (!ok)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 绑定或更换当前账号邮箱
        /// </summary>
        [Authorize]
        [PasswordConfirmed]
        public IActionResult BindEmail(string? email, string? code)
        {
            if (!_userService.BindEmail(_user.Id, email, code, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 读取“邮箱订阅消息提醒”设置
        /// </summary>
        [Authorize]
        public IActionResult GetEmailNotifySetting()
        {
            return this.ApiResp(_emailNotifySettingService.Get(_user.Id));
        }

        /// <summary>
        /// 保存“邮箱订阅消息提醒”设置
        /// </summary>
        [Authorize]
        public IActionResult SetEmailNotifySetting([FromBody]EmailNotifySettingRequest req)
        {
            if (!_emailNotifySettingService.TrySet(req.Enabled, req.DelayMinutes, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public class EmailNotifySettingRequest
        {
            public bool Enabled { get; set; }
            public int DelayMinutes { get; set; }
        }

        [Authorize]
        [AuthGranted]
        public IActionResult EditExe([FromBody]UserComModelRequest model)
        {
            if (!_userService.TryEdit(
                    model.Id ,model.Name, model.Pwd, model.Desc, model.VerifyPwd, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.SuperAdmin)]
        public IActionResult ResetPwd(int id, string pwd)
        {
            if (!_userService.ResetPwd(id, pwd, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public IActionResult GetInfoByName(string name)
        {
            UserComModel? u = _userService.GetByNameForView(name, _user.Type, out string? errmsg);
            if(u is null)
                return this.ApiFailedResp(errmsg ?? $"找不到用户[{name}]");
            return this.ApiResp(u);
        }

        /// <summary>
        /// 高危操作：发送邮箱验证码
        /// </summary>
        [Authorize]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 3)]
        public async Task<IActionResult> SendHighRiskActionEmailCode(string? humanVerificationTicket)
        {
            var ip = HumanVerificationService.ResolveClientIp(HttpContext);
            if (_humanVerification.IsOperationRequired(HumanVerificationService.OpHighRisk, _user.Id, (int)_user.Type))
            {
                if (!_humanVerification.ConsumeTicket(ip, humanVerificationTicket, out string? verifyErr))
                    return this.ApiFailedResp(verifyErr);
            }
            var (ok, errmsg) = await _userService.SendHighRiskActionEmailCode(_user.Id);
            if (!ok)
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        /// <summary>
        /// 高危操作：验证邮箱验证码并返回一次性验证令牌
        /// </summary>
        [Authorize]
        [RateLimited(slidingWindowMs: 60000, maxCountWithin: 5)]
        public IActionResult VerifyHighRiskActionEmailCode(string? code)
        {
            if (!_userService.VerifyHighRiskActionEmailCode(_user.Id, code, out string? token, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp((object?)token);
        }

        [Authorize]
        public IActionResult VerifyPwd(string? password)
        {
            if (!_userService.VerifyPwd(_user.Id, password, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [PasswordConfirmed]
        public IActionResult Deactivate()
        {
            if (!_userService.DeactivateSelf(_user.Id, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [AuthGranted(nameof(id))]
        public IActionResult ReplaceAvatar(int id, int materialId)
        {
            if(!_userService.ReplaceAvatar(id, materialId, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        [Authorize]
        [UserTypeRestricted(UserType.Admin)]
        public IActionResult SetUserType(int id, UserType type)
        {
            var currentUserType = _user.Type;
            if (!_userService.SetUserType(id, type, currentUserType, out string? errmsg))
                return this.ApiFailedResp(errmsg);
            return this.ApiResp();
        }

        public IActionResult GetInfo(int id)
        {
            UserComModel? model = _userService.GetByIdForView(id, _user.Type);
            if (model is null)
                return this.ApiFailedResp("找不到指定用户");
            return this.ApiResp(model);
        }

        public class UserComModelRequest : UserComModel, IAuthGrantableRequestModel
        {
            public int AuthGrantOnId => Id;
            /// <summary>修改密码时用于验证原密码</summary>
            public string? VerifyPwd { get; set; }
        }
    }
}
