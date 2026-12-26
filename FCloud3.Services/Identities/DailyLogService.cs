using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Wiki;
using FCloud3.Repos.Files;
using FCloud3.Services.Etc;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 管理员操作的“当日整合日志”：汇总当天操作记录、评论、注册、素材、用户组等写入类操作
    /// </summary>
    public class DailyLogService(
        OpRecordRepo opRecordRepo,
        CommentRepo commentRepo,
        UserRepo userRepo,
        MaterialRepo materialRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        WikiItemRepo wikiItemRepo,
        ChatReportRepo chatReportRepo)
    {
        public class LogItem
        {
            public string Time { get; set; } = "";
            public int UserId { get; set; }
            public string UserName { get; set; } = "";
            public string Category { get; set; } = "";
            public string CategoryText { get; set; } = "";
            public string Action { get; set; } = "";
            public string Target { get; set; } = "";
            public string Detail { get; set; } = "";
            public long SortKey { get; set; }
        }

        private string UserName(int uid)
        {
            if (uid == 0) return "系统";
            if (uid < 0) return "未知用户";
            var u = userRepo.All.FirstOrDefault(x => x.Id == uid);
            if (u is null) return $"用户ID:{uid}";
            return u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? $"用户ID:{uid}");
        }

        private string WikiTitle(int wikiId)
        {
            var w = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId);
            return w is null ? $"词条ID:{wikiId}" : $"{w.Title}（词条ID:{wikiId}）";
        }

        private string GroupName(int groupId)
        {
            var g = userGroupRepo.All.FirstOrDefault(x => x.Id == groupId);
            return g is null ? $"用户组ID:{groupId}" : $"{g.Name}（用户组ID:{groupId}）";
        }

        private static string OpTypeText(OpRecordOpType t) => t switch
        {
            OpRecordOpType.Create => "创建",
            OpRecordOpType.Edit => "编辑",
            OpRecordOpType.EditImportant => "重要修改",
            OpRecordOpType.Remove => "删除",
            _ => "操作"
        };

        private static string TargetTypeText(OpRecordTargetType t) => t switch
        {
            OpRecordTargetType.WikiItem => "词条",
            OpRecordTargetType.WikiPara => "词条段落",
            OpRecordTargetType.TextSection => "文本段",
            OpRecordTargetType.FreeTable => "自由表格",
            OpRecordTargetType.FileDir => "文件目录",
            OpRecordTargetType.FileItem => "文件",
            OpRecordTargetType.UserGroup => "用户组",
            OpRecordTargetType.User => "用户",
            OpRecordTargetType.SiteAnnouncement => "全屏公告",
            OpRecordTargetType.InviteCode => "邀请码",
            OpRecordTargetType.InviteCodeUse => "邀请码注册",
            _ => "对象"
        };

        private static string InviteCodeTarget(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return "邀请码";
            var match = Regex.Match(content, @"邀请码\s+([A-Z0-9_-]{4,32})", RegexOptions.IgnoreCase);
            return match.Success ? $"邀请码 {match.Groups[1].Value.ToUpperInvariant()}" : "邀请码";
        }

        public List<LogItem> List(DateTime day)
        {
            var start = day.Date;
            var end = start.AddDays(1);
            var items = new List<LogItem>();

            // 1. 操作记录（词条、文件、账号等）
            var ops = opRecordRepo.All
                .Where(x => !x.Deleted && x.Created >= start && x.Created < end)
                .ToList();
            foreach (var op in ops)
            {
                string content = op.Content ?? "";
                string target = op.TargetType switch
                {
                    OpRecordTargetType.WikiItem => WikiTitle(op.ObjA),
                    OpRecordTargetType.WikiPara => WikiTitle(op.ObjA),
                    OpRecordTargetType.UserGroup => GroupName(op.ObjA),
                    OpRecordTargetType.User => $"用户：{UserName(op.ObjA)}（用户ID:{op.ObjA}）",
                    OpRecordTargetType.FileDir => $"文件目录ID:{op.ObjA}",
                    OpRecordTargetType.FileItem => $"文件ID:{op.ObjA}",
                    OpRecordTargetType.TextSection => $"文本段ID:{op.ObjA}",
                    OpRecordTargetType.FreeTable => $"自由表格ID:{op.ObjA}",
                    OpRecordTargetType.SiteAnnouncement => "全屏公告",
                    OpRecordTargetType.InviteCode => InviteCodeTarget(content),
                    OpRecordTargetType.InviteCodeUse => $"用户：{UserName(op.ObjB)}（用户ID:{op.ObjB}）",
                    _ => $"对象ID:{op.ObjA}"
                };
                bool isEmailBind = op.TargetType == OpRecordTargetType.User
                    && content.Contains("绑定邮箱");
                bool isEmailChange = op.TargetType == OpRecordTargetType.User
                    && content.Contains("的邮箱由");
                bool isEmailLog = isEmailBind || isEmailChange;
                bool isPasswordReset = op.TargetType == OpRecordTargetType.User
                    && content.Contains("已经使用[")
                    && content.Contains("]重置密码");
                bool isAnnouncement = op.TargetType == OpRecordTargetType.SiteAnnouncement;
                bool isInviteCode = op.TargetType == OpRecordTargetType.InviteCode;
                bool isInviteCodeUse = op.TargetType == OpRecordTargetType.InviteCodeUse;
                string logCategory = isAnnouncement ? "announcement"
                    : (isInviteCode || isInviteCodeUse ? "invitecode"
                    : (isPasswordReset ? "passwordreset" : (isEmailLog ? "email" : "operation")));
                string logCategoryText = isAnnouncement ? "公告"
                    : (isInviteCode || isInviteCodeUse ? "邀请码"
                    : (isPasswordReset ? "密码重置" : (isEmailLog ? "邮箱绑定" : TargetTypeText(op.TargetType))));
                string logAction = isAnnouncement
                    ? (op.OpType == OpRecordOpType.Remove ? "清除公告" : "保存公告")
                    : (isInviteCodeUse ? "使用邀请码注册"
                    : (isInviteCode
                        ? (op.OpType == OpRecordOpType.Create ? "添加邀请码"
                            : (op.OpType == OpRecordOpType.Remove ? "删除邀请码" : "更改邀请码"))
                        : (isPasswordReset
                            ? "自助重置密码"
                            : (isEmailLog ? (isEmailChange ? "更换绑定邮箱" : "绑定邮箱") : $"{OpTypeText(op.OpType)}{TargetTypeText(op.TargetType)}"))));
                items.Add(new LogItem
                {
                    Time = op.Created.ToString("HH:mm:ss"),
                    SortKey = op.Created.Ticks,
                    UserId = op.CreatorUserId,
                    UserName = UserName(op.CreatorUserId),
                    Category = logCategory,
                    CategoryText = logCategoryText,
                    Action = logAction,
                    Target = target,
                    Detail = content
                });
            }

            // 2. 评论、举报、违规提醒
            var comments = commentRepo.All
                .Where(x => x.Created >= start && x.Created < end)
                .ToList();
            foreach (var c in comments)
            {
                int wikiId = c.TargetObjId;
                string action = "发表评论";
                string categoryText = "评论";
                if (c.TargetType == CommentTargetType.WikiReport)
                {
                    action = "举报词条";
                    categoryText = "举报";
                }
                else if (c.TargetType == CommentTargetType.CommentReport)
                {
                    action = "举报评论";
                    categoryText = "举报";
                    var cmt = commentRepo.All.FirstOrDefault(x => x.Id == c.TargetObjId);
                    wikiId = cmt?.TargetObjId ?? 0;
                }
                else if (c.TargetType == CommentTargetType.WikiReminder)
                {
                    action = "发送违规提醒";
                    categoryText = "违规提醒";
                }
                else if (c.TargetType != CommentTargetType.Wiki)
                {
                    continue;
                }
                items.Add(new LogItem
                {
                    Time = c.Created.ToString("HH:mm:ss"),
                    SortKey = c.Created.Ticks,
                    UserId = c.CreatorUserId,
                    UserName = UserName(c.CreatorUserId),
                    Category = "comment",
                    CategoryText = categoryText,
                    Action = action,
                    Target = wikiId > 0 ? WikiTitle(wikiId) : $"评论ID:{c.Id}",
                    Detail = (c.Content ?? "") + (c.Deleted ? "（记录已删除）" : "")
                });
            }

            // 3. 当天注册的账号
            var newUsers = userRepo.All
                .Where(x => x.Created >= start && x.Created < end)
                .ToList();
            foreach (var u in newUsers)
            {
                var inviteUse = ops.FirstOrDefault(x =>
                    x.TargetType == OpRecordTargetType.InviteCodeUse && x.ObjB == u.Id);
                items.Add(new LogItem
                {
                    Time = u.Created.ToString("HH:mm:ss"),
                    SortKey = u.Created.Ticks,
                    UserId = u.Id,
                    UserName = u.Name ?? $"用户ID:{u.Id}",
                    Category = "user",
                    CategoryText = "账号",
                    Action = "注册账号",
                    Target = $"{u.Name}（用户ID:{u.Id}）",
                    Detail = $"等级：{UserTypes.Readable(u.Type)}"
                        + (inviteUse is null ? "" : $"；凭{InviteCodeTarget(inviteUse.Content)}注册")
                        + (u.Deleted ? "，已注销" : "")
                });
            }

            // 4. 素材上传与修改
            var materials = materialRepo.All
                .Where(x => (x.Created >= start && x.Created < end) || (x.Updated >= start && x.Updated < end))
                .ToList();
            foreach (var m in materials)
            {
                bool createdToday = m.Created >= start && m.Created < end;
                var time = createdToday ? m.Created : m.Updated;
                items.Add(new LogItem
                {
                    Time = time.ToString("HH:mm:ss"),
                    SortKey = time.Ticks,
                    UserId = m.CreatorUserId,
                    UserName = UserName(m.CreatorUserId),
                    Category = "material",
                    CategoryText = "素材",
                    Action = createdToday ? "上传素材" : "修改素材",
                    Target = $"{m.Name}（素材ID:{m.Id}）",
                    Detail = (m.Desc ?? "") + (m.Deleted ? "（素材已删除）" : "")
                });
            }

            // 5. 用户组创建与成员加入
            var groups = userGroupRepo.All
                .Where(x => x.Created >= start && x.Created < end)
                .ToList();
            foreach (var g in groups)
            {
                items.Add(new LogItem
                {
                    Time = g.Created.ToString("HH:mm:ss"),
                    SortKey = g.Created.Ticks,
                    UserId = g.CreatorUserId,
                    UserName = UserName(g.CreatorUserId),
                    Category = "group",
                    CategoryText = "用户组",
                    Action = "创建用户组",
                    Target = $"{g.Name}（用户组ID:{g.Id}）",
                    Detail = $"组长：{UserName(g.OwnerUserId)}（用户ID:{g.OwnerUserId}）"
                });
            }
            var joins = userToGroupRepo.All
                .Where(x => !x.Deleted && x.Created >= start && x.Created < end)
                .ToList();
            foreach (var j in joins)
            {
                items.Add(new LogItem
                {
                    Time = j.Created.ToString("HH:mm:ss"),
                    SortKey = j.Created.Ticks,
                    UserId = j.CreatorUserId,
                    UserName = UserName(j.CreatorUserId),
                    Category = "group",
                    CategoryText = "用户组",
                    Action = j.Type == UserToGroupType.Member ? "成员加入用户组" : "邀请用户加入用户组",
                    Target = GroupName(j.GroupId),
                    Detail = j.Type == UserToGroupType.Member ? $"成员：{UserName(j.UserId)}（用户ID:{j.UserId}）" : $"受邀用户：{UserName(j.UserId)}（用户ID:{j.UserId}）"
                });
            }

            // 6. 聊天举报提交与审核
            var chatReports = chatReportRepo.All
                .Where(x => (x.Created >= start && x.Created < end)
                    || (x.HandledAt != null && x.HandledAt >= start && x.HandledAt < end))
                .ToList();
            foreach (var r in chatReports)
            {
                string reportTarget = r.MessageKind == ChatReportMessageKind.Group
                    ? $"群组：{GroupName(r.GroupId)} → {UserName(r.TargetUserId)}（用户ID:{r.TargetUserId}）"
                    : $"私聊：{UserName(r.TargetUserId)}（用户ID:{r.TargetUserId}）";
                string reason = (r.Reason ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                string snapshot = (r.ContentSnapshot ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (snapshot.Length > 160)
                    snapshot = snapshot[..160] + "…";
                if (r.Created >= start && r.Created < end)
                {
                    items.Add(new LogItem
                    {
                        Time = r.Created.ToString("HH:mm:ss"),
                        SortKey = r.Created.Ticks,
                        UserId = r.ReporterUserId,
                        UserName = UserName(r.ReporterUserId),
                        Category = "chatreport",
                        CategoryText = "聊天举报",
                        Action = "提交聊天举报",
                        Target = $"举报#{r.Id} · {reportTarget}",
                        Detail = $"理由：{reason}；消息：{snapshot}"
                    });
                }
                if (r.HandledAt is null || r.HandledAt < start || r.HandledAt >= end)
                    continue;
                string action = r.Status switch
                {
                    ChatReportStatus.Valid => "核实聊天举报",
                    ChatReportStatus.Invalid => "驳回聊天举报",
                    ChatReportStatus.Duplicate => "聊天举报标为重复",
                    _ => "处理聊天举报"
                };
                string detail = r.Status switch
                {
                    ChatReportStatus.Valid => $"处罚：{r.PunishmentText ?? "已执行"}；累计第{r.ViolationCount}次违规",
                    ChatReportStatus.Invalid => "举报未通过",
                    ChatReportStatus.Duplicate => "该消息已有有效处罚，本次未重复处罚",
                    _ => r.PunishmentText ?? ""
                };
                items.Add(new LogItem
                {
                    Time = r.HandledAt.Value.ToString("HH:mm:ss"),
                    SortKey = r.HandledAt.Value.Ticks,
                    UserId = r.HandlerUserId,
                    UserName = UserName(r.HandlerUserId),
                    Category = "chatreport",
                    CategoryText = "聊天举报",
                    Action = action,
                    Target = $"举报#{r.Id} · {reportTarget}",
                    Detail = detail
                });
            }

            // 7. 高危安全操作（全部退出登录、限制登录、取消限制登录）
            foreach (var a in SecurityActionLogService.List(day))
            {
                if (!DateTime.TryParse(a.Time, out var time))
                    continue;
                string action = a.Action switch
                {
                    "logoutAll" => "全部退出登录",
                    "restrict" => "限制用户登录",
                    "unrestrict" => "取消限制登录",
                    "humanVerification" => "人机验证设置",
                    "humanVerificationSub" => $"人机验证{a.TargetUserName}",
                    "emailSettings" => "邮件服务配置",
                    _ => "安全操作"
                };
                string target = a.Action == "logoutAll"
                    ? "全站所有用户"
                    : a.Action == "humanVerification"
                        ? $"全站人机验证：{a.TargetUserName}"
                        : a.Action == "humanVerificationSub"
                            ? "全站人机验证配置"
                            : a.Action == "emailSettings"
                                ? $"全站邮件服务：{a.TargetUserName}"
                                : $"{a.TargetUserName}（用户ID:{a.TargetUserId}）";
                string detail = a.Action switch
                {
                    "logoutAll" => "使全站此前签发的登录凭证全部失效",
                    "restrict" => "目标用户立即退出，取消限制前无法登录",
                    "unrestrict" => "恢复目标用户的登录权限",
                    "humanVerification" => string.IsNullOrWhiteSpace(a.Detail)
                        ? "控制登录、注册、找回密码和高危操作是否需要人机验证"
                        : a.Detail,
                    "humanVerificationSub" => string.IsNullOrWhiteSpace(a.Detail)
                        ? "修改人机验证预设或单独配置"
                        : a.Detail,
                    "emailSettings" => string.IsNullOrWhiteSpace(a.Detail)
                        ? "修改 SMTP 邮件服务配置"
                        : a.Detail,
                    _ => ""
                };
                items.Add(new LogItem
                {
                    Time = time.ToString("HH:mm:ss"),
                    SortKey = time.Ticks,
                    UserId = a.OperatorId,
                    UserName = string.IsNullOrWhiteSpace(a.OperatorName) ? "未知用户" : a.OperatorName,
                    Category = "security",
                    CategoryText = "安全操作",
                    Action = action,
                    Target = target,
                    Detail = detail
                });
            }

            return items.OrderByDescending(x => x.SortKey).ToList();
        }
    }
}
