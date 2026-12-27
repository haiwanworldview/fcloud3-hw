using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc.Index;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Messages;
using FCloud3.Services.Etc;
using FCloud3.Services.Files.Storage.Abstractions;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Identities
{
    public partial class UserService(
        UserRepo repo,
        MaterialRepo materialRepo,
        OpRecordRepo opRecordRepo,
        IUserPwdEncryption userPwdEncryption,
        IStorage storage,
        IOperatingUserIdProvider operatingUserIdProvider,
        WikiItemRepo wikiItemRepo,
        NotificationService notificationService,
        EmailSenderService emailSenderService,
        EmailBindCodeService emailBindCodeService,
        PasswordResetCodeService passwordResetCodeService,
        HighRiskEmailCodeService highRiskEmailCodeService,
        DefaultUserGroupService defaultUserGroupService)
    {
        private readonly UserRepo _repo = repo;
        private readonly MaterialRepo _materialRepo = materialRepo;
        private readonly OpRecordRepo _opRecordRepo = opRecordRepo;
        private readonly IUserPwdEncryption _userPwdEncryption = userPwdEncryption;
        private readonly IStorage _storage = storage;
        private readonly IOperatingUserIdProvider _operatingUserIdProvider = operatingUserIdProvider;
        private readonly WikiItemRepo _wikiItemRepo = wikiItemRepo;
        private readonly NotificationService _notificationService = notificationService;
        private readonly EmailSenderService _emailSenderService = emailSenderService;
        private readonly EmailBindCodeService _emailBindCodeService = emailBindCodeService;
        private readonly PasswordResetCodeService _passwordResetCodeService = passwordResetCodeService;
        private readonly HighRiskEmailCodeService _highRiskEmailCodeService = highRiskEmailCodeService;
        private readonly DefaultUserGroupService _defaultUserGroupService = defaultUserGroupService;

        public const string StationMasterUserName = "admin";
        public static bool IsStationMasterName(string? name)
            => name?.Trim().Equals(StationMasterUserName, StringComparison.OrdinalIgnoreCase) == true;

        [GeneratedRegex("^[\\u4E00-\\u9FA5A-Za-z0-9_]+$")]
        private static partial Regex UsernameRegex();
        private const string UsernameRuleText = "用户名只能包含汉字、字母、数字、下划线";

        [GeneratedRegex("^[a-zA-Z]\\w{5,17}$")]
        private static partial Regex PwdRegex();
        private const string PasswordRuleText = "密码以字母开头，长度在6~18之间，只能包含字母、数字和下划线";
        private const string StationMasterPasswordLockedText = "站长的密码只能由站长本人更改";
        private const string HighLevelUserPasswordLockedText = "超管和站长的密码只能由本人更改";

        public UserComModel? GetById(int id, bool includeEmail = false)
        {
            var u = _repo.GetById(id);
            if(u is null)
                return null;
            string? avtStoreName = null;
            if(u.AvatarMaterialId > 0)
                avtStoreName = _materialRepo.CachedItemById(u.AvatarMaterialId)?.PathName;
            string avatarUrl = AvatarFullUrl(avtStoreName);
            return new UserComModel()
            {
                Id = u.Id,
                Name = u.Name,
                Pwd = null,
                AvatarMaterialId = u.AvatarMaterialId,
                AvatarSrc = avatarUrl,
                Type = u.Type,
                Desc = u.Desc,
                Email = includeEmail ? u.Email : null,
                Deactivated = u.Deleted
            };
        }

        public UserComModel? GetByIdForView(int id, UserType viewerType)
        {
            var u = _repo.GetById(id);
            if (u is null)
                return null;
            // 会员及游客不可访问游客账号的主页，表现为找不到用户
            if (u.Type == UserType.Tourist && viewerType < UserType.Admin)
                return null;
            return GetById(id);
        }

        public UserComModel? GetByName(string name)
        {
            var u = _repo.Existing.Where(x => x.Name == name).FirstOrDefault();
            if (u is null)
                return null;
            string? avtStoreName = null;
            if (u.AvatarMaterialId > 0)
                avtStoreName = _materialRepo.CachedItemById(u.AvatarMaterialId)?.PathName;
            string avatarUrl = AvatarFullUrl(avtStoreName);
            return new UserComModel()
            {
                Id = u.Id,
                Name = u.Name,
                Pwd = null,
                AvatarMaterialId = u.AvatarMaterialId,
                AvatarSrc = avatarUrl,
                Type = u.Type,
                Desc = u.Desc,
                Deactivated = u.Deleted
            };
        }

        /// <summary>
        /// 用户主页展示：游客不可见；会员只看到"已注销"；管理及以上可看到注销前资料
        /// </summary>
        public UserComModel? GetByNameForView(string name, UserType viewerType, out string? errmsg)
        {
            errmsg = null;
            var u = _repo.GetByNameIncludingDeleted(name);
            if (u is null)
            {
                errmsg = "找不到用户";
                return null;
            }
            // 会员及游客不可访问游客账号的主页，表现为找不到用户
            if (u.Type == UserType.Tourist && viewerType < UserType.Admin)
            {
                errmsg = "找不到用户";
                return null;
            }
            if (!u.Deleted)
                return GetByName(name);
            if (viewerType < UserType.Member)
            {
                //对游客而言，注销账户的主页与不存在的页面表现一致
                errmsg = "找不到用户";
                return null;
            }
            var model = new UserComModel
            {
                Id = u.Id,
                Name = u.Name,
                Type = u.Type,
                Deactivated = true
            };
            if (viewerType >= UserType.Admin)
            {
                string? avtStoreName = null;
                if (u.AvatarMaterialId > 0)
                    avtStoreName = _materialRepo.CachedItemById(u.AvatarMaterialId)?.PathName;
                model.AvatarMaterialId = u.AvatarMaterialId;
                model.AvatarSrc = AvatarFullUrl(avtStoreName);
                model.Desc = u.Desc;
            }
            return model;
        }

        /// <summary>
        /// 注销当前账户：保留用户记录与ID，禁止登录，隐藏其全部词条
        /// </summary>
        public bool DeactivateSelf(int uid, out string? errmsg)
        {
            errmsg = null;
            var u = _repo.GetByIdIncludingDeleted(uid);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            if (u.Deleted)
            {
                errmsg = "该账户已注销";
                return false;
            }
            if (u.Type >= UserType.StationMaster)
            {
                errmsg = "站长账号固定为 admin，不能注销";
                return false;
            }
            var ownedWikis = _wikiItemRepo.Existing.Where(x => x.OwnerUserId == uid).ToList();
            foreach (var w in ownedWikis)
            {
                w.Sealed = true;
                w.Hidden = true;
                _wikiItemRepo.TryUpdate(w, out _);
            }
            u.Deleted = true;
            u.PwdEncrypted = null;
            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            //账户注销后即时移出默认用户组（等级达标判定不再成立）
            _defaultUserGroupService.SyncUser(uid);
            _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, uid, 0,
                $"账户 {u.Name}({u.Id}) 已注销，隐藏其词条 {ownedWikis.Count} 个");
            _notificationService.HighRiskAction(NotificationService.HighRiskActionKind.Deactivate);
            return true;
        }

        public IndexResult<UserIndexItem> Index(IndexQuery q, bool includeDeactivated = false, UserType viewerType = UserType.Admin)
        {
            static string keyReplaceForLastOperation(string k)
            {
                if (k == nameof(UserIndexItem.LastOperation))
                    return nameof(User.Updated);
                return k;
            }
            var source = includeDeactivated ? _repo.All : _repo.Existing;
            // 会员及游客浏览用户列表时，不显示游客账号；管理及以上可见全部
            if (viewerType < UserType.Admin)
                source = source.Where(x => x.Type != UserType.Tourist);
            var pagedUser = _repo.IndexFilterOrder(source, q, keyReplaceForLastOperation)
                .TakePage(q, out int totalCount, out int pageIdx, out int pageCount);
            var lines = (
                from user in pagedUser
                join material in _materialRepo.Existing on user.AvatarMaterialId equals material.Id into userWithAvt
                from mt in userWithAvt.DefaultIfEmpty()
                select new { 
                    User = user, 
                    Avatar = mt.StorePathName }).ToList();
            var items = lines.ConvertAll(x => new UserIndexItem(x.User, AvatarFullUrl(x.Avatar)));
            return new IndexResult<UserIndexItem>(items, pageIdx, pageCount, totalCount);
        }

        public User? TryMatchNamePwd(string name,string pwd, out string? errmsg)
        {
            var u = _repo.GetByName(name).FirstOrDefault();
            if(u is null)
            {
                var deactivated = _repo.GetByNameIncludingDeleted(name);
                errmsg = deactivated is { Deleted: true } ? "该账户已注销，无法登录" : "用户名不存在";
                return null;
            }    
            if(u.PwdEncrypted != _userPwdEncryption.Run(pwd))
            {
                errmsg = "密码错误";
                return null;
            }
            errmsg = null;
            return u;
        }

        /// <summary>
        /// 登录时可使用用户名、用户ID或已绑定邮箱
        /// </summary>
        public User? TryMatchLoginPwd(string? identifier, string pwd, out string? errmsg)
        {
            errmsg = null;
            identifier = (identifier ?? "").Trim();
            if (identifier.Length == 0)
            {
                errmsg = "请填写用户名、用户ID或邮箱";
                return null;
            }
            User? u = null;
            bool byId = int.TryParse(identifier, out int uid) && uid > 0;
            bool byEmail = identifier.Contains('@');
            if (byId)
            {
                u = _repo.GetByIdIncludingDeleted(uid);
                if (u is null)
                {
                    errmsg = "用户ID不存在";
                    return null;
                }
            }
            else if (byEmail)
            {
                string emailLower = identifier.ToLowerInvariant();
                u = _repo.All.FirstOrDefault(x => x.Email != null && x.Email.ToLower() == emailLower);
                if (u is null)
                {
                    errmsg = "该邮箱未绑定任何账号";
                    return null;
                }
            }
            else
            {
                return TryMatchNamePwd(identifier, pwd, out errmsg);
            }
            if (u.Deleted)
            {
                errmsg = "该账户已注销，无法登录";
                return null;
            }
            if (u.PwdEncrypted != _userPwdEncryption.Run(pwd))
            {
                errmsg = "密码错误";
                return null;
            }
            return u;
        }

        public static bool BasicInfoCheck(string? name,string pwd,string? desc, out string? errmsg,bool allowEmptyPwd=false)
        {
            errmsg = null;
            if (string.IsNullOrEmpty(name))
            {
                errmsg = "用户名不能为空"; return false;
            }
            if (!allowEmptyPwd && string.IsNullOrEmpty(pwd))
            {
                errmsg = "密码不能为空"; return false;
            }
            if (!UsernameRegex().IsMatch(name))
            {
                errmsg = UsernameRuleText; return false;
            }
            if (!allowEmptyPwd && !PwdRegex().IsMatch(pwd))
            {
                errmsg = PasswordRuleText; return false;
            }
            if (desc is { } && desc.Length > 64)
            {
                errmsg = "个人简介不得长于64字符";
                return false;
            }
            if (desc is { })
            {
                if (desc.Count(c => c == '\n') > 2)
                {
                    errmsg = "个人简介不得多于三行";
                    return false;
                }
            }
            return true;
        }

        public bool TryCreate(string? name, string? pwd, string? inviteCode, out string? errmsg)
        {
            pwd ??= "";
            if (!BasicInfoCheck(name, pwd, null, out errmsg))
                return false;
            if (IsStationMasterName(name))
            {
                errmsg = "admin 为站长专用用户名，不能注册";
                return false;
            }
            if (!InviteCodeService.Check(inviteCode, out var usedInvite, out errmsg))
                return false;

            User u = new()
            {
                Name = name,
                PwdEncrypted = _userPwdEncryption.Run(pwd),
                Type = usedInvite is not null ? UserType.Member : UserType.Tourist
            };
            var id = _repo.TryAddAndGetId(u, out errmsg);
            if (id > 0)
            {
                if (usedInvite is not null)
                {
                    _opRecordRepo.Record(OpRecordOpType.Create, OpRecordTargetType.InviteCodeUse, 0, id,
                        $"使用邀请码 {usedInvite.Code} 注册，等级自动转为会员");
                }
                //会员注册后自动进入默认用户组
                _defaultUserGroupService.SyncUser(id);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 高危操作：向当前用户绑定邮箱发送验证码
        /// </summary>
        public async Task<(bool ok, string? errmsg)> SendHighRiskActionEmailCode(int uid)
        {
            var u = _repo.GetById(uid);
            if (u is null)
                return (false, "找不到指定用户");
            string? email = u.Email?.Trim();
            if (string.IsNullOrEmpty(email))
                return (false, "当前账号未绑定邮箱，请使用密码验证");
            if (!_emailSenderService.IsConfigured())
                return (false, "邮件服务尚未配置，请使用密码验证");

            string? code = _highRiskEmailCodeService.Create(uid, email, out string? errmsg);
            if (code is null)
                return (false, errmsg);
            bool sent = await _emailSenderService.SendHighRiskActionCodeAsync(email, u.Name ?? "用户", code);
            if (!sent)
            {
                _highRiskEmailCodeService.Discard(uid, email);
                return (false, "验证码邮件发送失败，请稍后重试");
            }
            return (true, null);
        }

        /// <summary>
        /// 高危操作：邮箱验证码验证通过后签发一次性验证令牌
        /// </summary>
        public bool VerifyHighRiskActionEmailCode(int uid, string? code, out string? token, out string? errmsg)
        {
            token = null;
            var u = _repo.GetById(uid);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            string? email = u.Email?.Trim();
            if (string.IsNullOrEmpty(email))
            {
                errmsg = "当前账号未绑定邮箱，请使用密码验证";
                return false;
            }
            return _highRiskEmailCodeService.ValidateAndConsume(uid, email, code, out token, out errmsg);
        }

        /// <summary>
        /// 核对当前登录用户的原密码（高危操作前的二次验证）
        /// </summary>
        public bool VerifyPwd(int uid, string? pwd, out string? errmsg)
        {
            errmsg = null;
            if (string.IsNullOrEmpty(pwd))
            {
                errmsg = "请输入密码";
                return false;
            }
            var u = _repo.GetByIdIncludingDeleted(uid);
            if (u is null || u.Deleted)
            {
                errmsg = "账户状态异常，无法验证";
                return false;
            }
            if (pwd.StartsWith(HighRiskEmailCodeService.TokenPrefix, StringComparison.Ordinal))
                return _highRiskEmailCodeService.ValidateToken(uid, pwd, out errmsg);
            if (u.PwdEncrypted != _userPwdEncryption.Run(pwd))
            {
                errmsg = "密码错误，请重输";
                return false;
            }
            return true;
        }

        public bool TryEdit(int id, string? name,string? pwd, string? desc, string? verifyPwd, out string? errmsg)
        {
            pwd ??= "";
            if (!BasicInfoCheck(name, pwd, desc, out errmsg, allowEmptyPwd:true))
                return false;
            User? u = _repo.GetById(id) ?? throw new Exception("找不到指定ID的用户");
            if (!string.IsNullOrEmpty(pwd) && u.Type >= UserType.StationMaster
                && u.Id != _operatingUserIdProvider.Get())
            {
                errmsg = StationMasterPasswordLockedText;
                return false;
            }
            if (!string.IsNullOrEmpty(pwd) && !VerifyPwd(id, verifyPwd, out errmsg))
                return false;

            bool nameChanged = name != u.Name;
            if (nameChanged)
            {
                if (IsStationMasterName(u.Name))
                {
                    errmsg = "站长的用户名固定为 admin，不能修改";
                    return false;
                }
                if (IsStationMasterName(name))
                {
                    errmsg = "admin 为站长专用用户名，其他成员不能使用";
                    return false;
                }
            }
            u.Name = name;
            if (!string.IsNullOrEmpty(pwd))
                u.PwdEncrypted = _userPwdEncryption.Run(pwd);
            u.Desc = desc;

            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            if (!string.IsNullOrEmpty(pwd))
                PasswordRevokeService.Revoke(id);
            return true;
        }

        private bool NormalizeEmail(string? email, out string normalized, out string? errmsg)
        {
            normalized = "";
            errmsg = null;
            email = (email ?? "").Trim();
            if (email.Length == 0)
            {
                errmsg = "请输入邮箱";
                return false;
            }
            if (email.Length > 128)
            {
                errmsg = "邮箱长度不能超过128个字符";
                return false;
            }
            try
            {
                var addr = new MailAddress(email);
                if (!string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase))
                {
                    errmsg = "邮箱格式不正确";
                    return false;
                }
                normalized = addr.Address.ToLowerInvariant();
                return true;
            }
            catch
            {
                errmsg = "邮箱格式不正确";
                return false;
            }
        }

        /// <summary>
        /// 发送邮箱绑定验证码，验证码10分钟内有效
        /// </summary>
        public async Task<(bool ok, string? errmsg)> SendBindEmailCode(int uid, string? email)
        {
            if (!NormalizeEmail(email, out string normalized, out string? errmsg))
                return (false, errmsg);
            var u = _repo.GetById(uid);
            if (u is null)
                return (false, "找不到指定用户");
            if (string.Equals(u.Email, normalized, StringComparison.OrdinalIgnoreCase))
                return (false, "该邮箱已绑定到当前账号");
            if (_repo.Existing.Any(x => x.Id != uid && x.Email != null && x.Email.ToLower() == normalized))
                return (false, "该邮箱已被其他账号绑定");
            if (!_emailSenderService.IsConfigured())
                return (false, "邮件服务尚未配置，请联系管理员");

            string? code = _emailBindCodeService.Create(uid, normalized, out errmsg);
            if (code is null)
                return (false, errmsg);
            bool sent = await _emailSenderService.SendBindCodeAsync(normalized, u.Name ?? "用户", code);
            if (!sent)
            {
                _emailBindCodeService.Discard(uid, normalized);
                return (false, "验证码邮件发送失败，请稍后重试");
            }
            return (true, null);
        }

        private User? FindUserForEmailReset(string? userName, string normalizedEmail)
        {
            userName = (userName ?? "").Trim();
            if (userName.Length == 0)
                return null;
            var u = _repo.Existing.FirstOrDefault(x => x.Name == userName);
            if (u is null || u.Email is null)
                return null;
            return string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase) ? u : null;
        }

        /// <summary>
        /// 自助重置密码：向用户绑定邮箱发送验证码
        /// </summary>
        public async Task<(bool ok, string? errmsg)> SendPasswordResetCode(string? userName, string? email)
        {
            if (!NormalizeEmail(email, out string normalized, out string? errmsg))
                return (false, errmsg);
            var u = FindUserForEmailReset(userName, normalized);
            if (u is null)
                return (false, "用户名与绑定邮箱不匹配，或该账号未绑定邮箱");
            if (!_emailSenderService.IsConfigured())
                return (false, "邮件服务尚未配置，请联系管理员");

            string? code = _passwordResetCodeService.Create(u.Id, normalized, out errmsg);
            if (code is null)
                return (false, errmsg);
            bool sent = await _emailSenderService.SendPasswordResetCodeAsync(normalized, u.Name ?? "用户", code);
            if (!sent)
            {
                _passwordResetCodeService.Discard(u.Id, normalized);
                return (false, "验证码邮件发送失败，请稍后重试");
            }
            return (true, null);
        }

        /// <summary>
        /// 自助重置密码：用户名、绑定邮箱、验证码必须完全匹配
        /// </summary>
        public bool ResetPasswordByEmail(string? userName, string? email, string? code, string? newPwd, out string? errmsg)
        {
            if (!NormalizeEmail(email, out string normalized, out errmsg))
                return false;
            newPwd = (newPwd ?? "").Trim();
            if (!PwdRegex().IsMatch(newPwd))
            {
                errmsg = PasswordRuleText;
                return false;
            }
            var u = FindUserForEmailReset(userName, normalized);
            if (u is null)
            {
                errmsg = "用户名与绑定邮箱不匹配，或该账号未绑定邮箱";
                return false;
            }
            if (!_passwordResetCodeService.ValidateAndConsume(u.Id, normalized, code, out errmsg))
                return false;

            u.PwdEncrypted = _userPwdEncryption.Run(newPwd);
            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            PasswordRevokeService.Revoke(u.Id);

            string notice = $"用户[{u.Name}][{u.Id}]已经使用[{normalized}]重置密码。";
            _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, u.Id, 0, notice);
            _notificationService.PasswordReset(u.Id);
            return true;
        }

        /// <summary>
        /// 绑定或更换当前账号邮箱，需要验证码
        /// </summary>
        public bool BindEmail(int uid, string? email, string? code, out string? errmsg)
        {
            if (!NormalizeEmail(email, out string normalized, out errmsg))
                return false;
            var u = _repo.GetById(uid);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            if (string.Equals(u.Email, normalized, StringComparison.OrdinalIgnoreCase))
                return true;
            if (_repo.Existing.Any(x => x.Id != uid && x.Email != null
                    && x.Email.ToLower() == normalized))
            {
                errmsg = "该邮箱已被其他账号绑定";
                return false;
            }
            if (!_emailBindCodeService.ValidateAndConsume(uid, normalized, code, out errmsg))
                return false;

            string? oldEmail = u.Email;
            u.Email = normalized;
            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, uid, 0,
                string.IsNullOrEmpty(oldEmail)
                    ? $"为 {u.Name}({u.Id}) 绑定邮箱 {normalized}"
                    : $"将 {u.Name}({u.Id}) 的邮箱由 {oldEmail} 改为 {normalized}");
            return true;
        }

        public bool ResetPwd(int id, string? pwd, out string? errmsg)
        {
            if (string.IsNullOrEmpty(pwd))
            {
                errmsg = "密码不能为空";
                return false;
            }
            var u = _repo.GetByIdEnsure(id);
            if (u.Type >= UserType.SuperAdmin && u.Id != _operatingUserIdProvider.Get())
            {
                errmsg = HighLevelUserPasswordLockedText;
                return false;
            }
            var encrypted = _userPwdEncryption.Run(pwd);
            u.PwdEncrypted = encrypted;
            var s = _repo.TryUpdate(u, out errmsg);
            if (s)
            {
                _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, id, 0,
                    $"为 {u.Name}({u.Id}) 重置密码");
                PasswordRevokeService.Revoke(id);
            }
            return s;
        }

        public bool ReplaceAvatar(int id, int materialId, out string? errmsg)
        {
            User? u = _repo.GetById(id) ?? throw new Exception("找不到指定ID的用户");
            u.AvatarMaterialId = materialId;
            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            return true;
        }
        public string DefaultAvatar() => User.defaultAvatar;
        public string AvatarFullUrl(string? x) => string.IsNullOrEmpty(x) ? User.defaultAvatar : _storage.FullUrl(x);

        public void SetLastUpdateToNow()
        {
            _repo.SetLastUpdateToNow();
        }

        /// <summary>
        /// 管理员按用户ID重置密码（格式校验与操作记录）
        /// </summary>
        public bool AdminSetPassword(int id, string? pwd, out string? errmsg)
        {
            pwd = (pwd ?? "").Trim();
            if (!PwdRegex().IsMatch(pwd))
            {
                errmsg = PasswordRuleText;
                return false;
            }
            var u = _repo.GetById(id);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            // 管理员不能重置超管、站长的密码
            if (u.Type >= UserType.SuperAdmin)
            {
                errmsg = "不能重置超管或站长的密码";
                return false;
            }
            return ResetPwd(id, pwd, out errmsg);
        }

        /// <summary>
        /// 管理员按用户ID修改用户名
        /// </summary>
        public bool AdminRename(int id, string? name, out string? errmsg)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0)
            {
                errmsg = "用户名不能为空";
                return false;
            }
            if (!UsernameRegex().IsMatch(name))
            {
                errmsg = UsernameRuleText;
                return false;
            }
            var u = _repo.GetById(id);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            if (u.Name == name)
            {
                errmsg = null;
                return true;
            }
            if (IsStationMasterName(u.Name))
            {
                errmsg = "站长的用户名固定为 admin，不能修改";
                return false;
            }
            if (IsStationMasterName(name))
            {
                errmsg = "admin 为站长专用用户名，其他成员不能使用";
                return false;
            }
            string oldName = u.Name ?? "";
            u.Name = name;
            if (!_repo.TryUpdate(u, out errmsg))
                return false;
            _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, id, 0,
                $"将用户名 {oldName} 改为 {name}");
            errmsg = null;
            return true;
        }

        public bool SetUserType(int id, UserType targetType, UserType operatingUserType, out string? errmsg)
        {
            var u = _repo.GetById(id);
            if(u is null)
            {
                errmsg = "找不到指定用户";
                return false;
            }
            var operatingUserId = _operatingUserIdProvider.Get();
            if (u.Id == operatingUserId && u.Type >= UserType.StationMaster && targetType != UserType.StationMaster)
            {
                errmsg = "站长不能更改自己的等级，只能保持站长";
                return false;
            }
            if (IsStationMasterName(u.Name) && targetType != UserType.StationMaster)
            {
                errmsg = "用户名为 admin 的账号只能保持站长等级";
                return false;
            }
            if (targetType == UserType.StationMaster && !IsStationMasterName(u.Name))
            {
                errmsg = "本站有且只能有 admin 一个站长";
                return false;
            }
            if (targetType == UserType.StationMaster && operatingUserType < UserType.StationMaster)
            {
                errmsg = "只有站长可以将成员设为站长";
                return false;
            }
            if (u.Type == UserType.StationMaster && operatingUserType < UserType.StationMaster)
            {
                errmsg = "只有站长可以调整站长等级";
                return false;
            }
            if(u.Type >= UserType.Admin || targetType >= UserType.Admin)
            {
                if(operatingUserType <= UserType.Admin)
                {
                    errmsg = "管理无权设置管理身份";
                    return false;
                }
            }
            string? record = null;
            if (u.Type != targetType)
                record = $"将 {u.Name} ({u.Id}) 的身份由 {UserTypes.Readable(u.Type)} 改为 {UserTypes.Readable(targetType)}";
            u.Type = targetType;
            if(_repo.TryUpdate(u, out errmsg))
            {
                //TODO:用户的上次活跃时间与模型更新时间是两码事，必须做区分
                if (record is not null)
                    _opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User, id, 0, record);
                //等级变化会牵动默认用户组的进出：达标自动加入，低于会员自动退出
                _defaultUserGroupService.SyncUser(id);
                return true;
            }
            return false;
        }

        public UserType GetCurrentUserType()
        {
            var uid = _operatingUserIdProvider.Get();
            return _repo.CachedItemById(uid)?.Type ?? UserType.Tourist;
        }

        public string UserTypeText(UserType type)
        {
            if(type == UserType.Tourist)
                return "游客";
            if(type == UserType.Member)
                return "成员";
            if(type == UserType.Admin)
                return "管理";
            if(type == UserType.SuperAdmin)
                return "超管";
            if(type == UserType.StationMaster)
                return "站长";
            return "未知";
        }


        /// <summary>
        /// 对应前端：\src\models\identities\user.ts
        /// </summary>
        public class UserComModel
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public string? Pwd { get; set; }
            public int AvatarMaterialId { get; set; }
            public string? AvatarSrc { get; set; }
            public string? Desc { get; set; }
            /// <summary>仅本人编辑资料时返回，避免公开资料泄露邮箱</summary>
            public string? Email { get; set; }
            public UserType Type { get; set; }
            /// <summary>账户是否已注销</summary>
            public bool Deactivated { get; set; }

            public static UserComModel ExcludePwd(User u, string avatarSrc)
            {
                return new UserComModel
                {
                    Id = u.Id,
                    Name = u.Name,
                    AvatarMaterialId = u.AvatarMaterialId,
                    AvatarSrc = avatarSrc,
                    Type = u.Type,
                };
            }
        }
        public class UserIndexItem
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string LastOperation { get; set; }
            public string? Avatar { get; set; }
            public UserType Type { get; set; }
            /// <summary>账户是否已注销（仅管理员可见此类记录）</summary>
            public bool Deleted { get; set; }
            public UserIndexItem(User u, string? avatar)
            {
                Id = u.Id;
                Name = u.Name ?? "??";
                LastOperation = u.Updated.ToString("yyyy/MM/dd HH:mm");
                Avatar = avatar;
                Type = u.Type;
                Deleted = u.Deleted;
            }
        }
    }

    public interface IUserPwdEncryption
    {
        public string Run(string password);
    }
}
