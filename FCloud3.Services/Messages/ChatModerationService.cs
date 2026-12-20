using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Services.Identities;

namespace FCloud3.Services.Messages
{
    public class ChatModerationService(
        ChatReportRepo reportRepo,
        ChatRestrictionRepo restrictionRepo,
        ChatMessageRepo chatMessageRepo,
        ChatMessageExtraRepo chatMessageExtraRepo,
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        UserToGroupRepo userToGroupRepo,
        UserGroupRepo userGroupRepo,
        UserRepo userRepo,
        UserService userService,
        NotificationService notificationService,
        OpRecordRepo opRecordRepo,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public const int MaxReasonLength = ChatReport.reasonMaxLength;

        public ChatModerationStatus Status()
        {
            int userId = operatingUserIdProvider.Get();
            var user = userRepo.CachedItemById(userId);
            var restriction = restrictionRepo.GetByUser(userId);
            bool muted = restriction?.MuteUntil is { } until && until > DateTime.Now;
            return new ChatModerationStatus(
                (user?.Type ?? UserType.Tourist) >= UserType.Member,
                muted,
                restriction?.MuteUntil?.ToString("yyyy-MM-dd HH:mm") ?? "",
                restriction?.ViolationCount ?? 0);
        }

        public bool TryEnsureCanSend(out string? errmsg)
        {
            errmsg = null;
            int userId = operatingUserIdProvider.Get();
            var user = userRepo.CachedItemById(userId);
            if (user is null || user.Type < UserType.Member)
            {
                errmsg = "聊天仅限会员及以上使用";
                return false;
            }
            var restriction = restrictionRepo.GetByUser(userId);
            if (restriction?.MuteUntil is { } until && until > DateTime.Now)
            {
                errmsg = $"你已被禁言，解除时间：{until:yyyy-MM-dd HH:mm}";
                return false;
            }
            return true;
        }

        public bool TryReport(ChatReportMessageKind kind, int messageId, string? reason,
            out int reportId, out string? errmsg)
        {
            reportId = 0;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0 || userRepo.CachedItemById(currentUserId)?.Type < UserType.Member)
            {
                errmsg = "聊天举报仅限会员及以上使用";
                return false;
            }
            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason) || reason.Length < 2)
            {
                errmsg = "请填写举报理由";
                return false;
            }
            if (reason.Length > MaxReasonLength)
                reason = reason[..MaxReasonLength];

            int targetUserId;
            int groupId = 0;
            string snapshot;
            if (kind == ChatReportMessageKind.Private)
            {
                var message = chatMessageRepo.GetById(messageId);
                if (message is null)
                {
                    errmsg = "该消息不存在或已被删除";
                    return false;
                }
                if (message.CreatorUserId == currentUserId)
                {
                    errmsg = "不能举报自己发送的消息";
                    return false;
                }
                if (message.ReceiverId != currentUserId)
                {
                    errmsg = "只能举报对方发送给你的私聊消息";
                    return false;
                }
                targetUserId = message.CreatorUserId;
                var extra = chatMessageExtraRepo.GetByMessageId(message.Id);
                snapshot = Snapshot(message.Content, extra?.AttachmentType, extra?.DisplayName);
            }
            else if (kind == ChatReportMessageKind.Group)
            {
                var message = groupMessageRepo.GetById(messageId);
                if (message is null)
                {
                    errmsg = "该消息不存在或已被删除";
                    return false;
                }
                if (!IsFormalMember(message.GroupId, currentUserId))
                {
                    errmsg = "只有组内正式成员才能举报群发消息";
                    return false;
                }
                if (message.CreatorUserId == currentUserId)
                {
                    errmsg = "不能举报自己发送的消息";
                    return false;
                }
                targetUserId = message.CreatorUserId;
                groupId = message.GroupId;
                var extra = groupMessageExtraRepo.GetByMessageId(message.Id);
                snapshot = Snapshot(message.Content, extra?.AttachmentType, extra?.DisplayName);
            }
            else
            {
                errmsg = "不支持的举报类型";
                return false;
            }

            var target = userRepo.GetById(targetUserId);
            if (target is null)
            {
                errmsg = "被举报用户不存在或已注销";
                return false;
            }
            if (target.Type == UserType.StationMaster)
            {
                errmsg = "站长的聊天不能被举报";
                return false;
            }
            if (reportRepo.GetByReporterAndMessage(currentUserId, kind, messageId) is not null)
            {
                errmsg = "你已经举报过这条消息";
                return false;
            }

            var report = new ChatReport
            {
                ReporterUserId = currentUserId,
                TargetUserId = targetUserId,
                MessageKind = kind,
                MessageId = messageId,
                GroupId = groupId,
                ContentSnapshot = snapshot,
                Reason = reason,
                Status = ChatReportStatus.Pending
            };
            reportRepo.Add(report);
            reportId = report.Id;
            notificationService.ChatReportSubmitted(report);
            return true;
        }

        public ChatReportListResult Reports(ChatReportStatus? status, int skip, int take)
        {
            take = Math.Clamp(take, 1, 100);
            skip = Math.Max(0, skip);
            var reports = reportRepo.TakeRange(status, skip, take);
            int total = reportRepo.Count(status);
            int pending = reportRepo.Count(ChatReportStatus.Pending);
            var userIds = reports.SelectMany(x => new[] { x.ReporterUserId, x.TargetUserId })
                .Distinct().ToList();
            var users = userRepo.All.Where(x => userIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted, x.Type }).ToList();
            //默认用户组 id 为 0，不能再用 >0 判断是否为群发举报，改按举报类型区分
            var groupIds = reports.Where(x => x.MessageKind == ChatReportMessageKind.Group)
                .Select(x => x.GroupId).Distinct().ToList();
            var groupNames = userGroupRepo.Existing.Where(x => groupIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name }).ToList();
            var restrictionCounts = restrictionRepo.Existing
                .Where(x => reports.Select(r => r.TargetUserId).Contains(x.UserId))
                .Select(x => new { x.UserId, x.ViolationCount })
                .ToList();
            var items = reports.Select(x =>
            {
                var reporter = users.FirstOrDefault(u => u.Id == x.ReporterUserId);
                var target = users.FirstOrDefault(u => u.Id == x.TargetUserId);
                var groupName = groupNames.FirstOrDefault(g => g.Id == x.GroupId)?.Name ?? "";
                int targetViolations = restrictionCounts.FirstOrDefault(r => r.UserId == x.TargetUserId)?.ViolationCount ?? 0;
                return new ChatReportItem(
                    x.Id,
                    x.ReporterUserId,
                    UserName(reporter?.Name, reporter?.Deleted, x.ReporterUserId),
                    x.TargetUserId,
                    UserName(target?.Name, target?.Deleted, x.TargetUserId),
                    target?.Type ?? UserType.Tourist,
                    x.MessageKind,
                    x.MessageId,
                    x.GroupId,
                    groupName,
                    x.ContentSnapshot ?? "",
                    x.Reason ?? "",
                    x.Status,
                    x.Created.ToString("yyyy-MM-dd HH:mm"),
                    x.HandledAt?.ToString("yyyy-MM-dd HH:mm") ?? "",
                    x.PunishmentText ?? "",
                    x.ViolationCount,
                    targetViolations);
            }).ToList();
            return new ChatReportListResult(items, total, pending);
        }

        public bool TryHandleReport(int reportId, bool valid, out string? resultText, out string? errmsg)
        {
            resultText = null;
            errmsg = null;
            int operatorId = operatingUserIdProvider.Get();
            var operatorUser = userRepo.CachedItemById(operatorId);
            if (operatorUser is null || operatorUser.Type < UserType.SuperAdmin)
            {
                errmsg = "只有超管及以上可以处理聊天举报";
                return false;
            }
            var report = reportRepo.GetById(reportId);
            if (report is null)
            {
                errmsg = "举报记录不存在";
                return false;
            }
            if (report.Status != ChatReportStatus.Pending)
            {
                errmsg = "该举报已经处理过了";
                return false;
            }
            if (report.TargetUserId == operatorId)
            {
                errmsg = "不能处理涉及自己的举报";
                return false;
            }
            var target = userRepo.GetById(report.TargetUserId);
            if (target is null)
            {
                errmsg = "被举报用户不存在或已注销";
                return false;
            }
            if (target.Type == UserType.StationMaster)
            {
                errmsg = "站长的聊天不能被举报或惩罚";
                return false;
            }

            report.HandlerUserId = operatorId;
            report.HandledAt = DateTime.Now;
            if (!valid)
            {
                report.Status = ChatReportStatus.Invalid;
                report.PunishmentText = "举报未通过";
                reportRepo.Update(report);
                notificationService.ChatReportHandled(report);
                resultText = "已驳回该举报";
                return true;
            }

            if (reportRepo.HasValidReportForMessage(report.MessageKind, report.MessageId, report.Id))
            {
                report.Status = ChatReportStatus.Duplicate;
                report.PunishmentText = "该消息已有一次有效处罚";
                reportRepo.Update(report);
                notificationService.ChatReportHandled(report);
                resultText = "该消息已有一次有效处罚，本次不重复处罚";
                return true;
            }

            var restriction = restrictionRepo.GetByUser(target.Id);
            int nextCount = (restriction?.ViolationCount ?? 0) + 1;
            string punishment;
            DateTime? muteUntil = null;
            if (nextCount == 1)
            {
                punishment = "禁言 5 分钟";
                muteUntil = DateTime.Now.AddMinutes(5);
            }
            else if (nextCount == 2)
            {
                punishment = "禁言 1 小时";
                muteUntil = DateTime.Now.AddHours(1);
            }
            else if (nextCount == 3)
            {
                punishment = "禁言 1 天";
                muteUntil = DateTime.Now.AddDays(1);
            }
            else
            {
                punishment = "转为游客";
                if (!userService.SetUserType(target.Id, UserType.Tourist, operatorUser.Type, out errmsg))
                    return false;
            }

            if (nextCount <= 3)
                restrictionRepo.Set(target.Id, nextCount, muteUntil);
            else
                restrictionRepo.Set(target.Id, nextCount, null);

            report.Status = ChatReportStatus.Valid;
            report.ViolationCount = nextCount;
            report.PunishmentText = punishment;
            reportRepo.Update(report);
            notificationService.ChatReportHandled(report);
            notificationService.ChatPunishment(report);
            opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User,
                target.Id, report.Id,
                $"聊天举报#{report.Id}核实通过，对{target.Name}（{target.Id}）执行：{punishment}");
            resultText = $"已核实并执行：{punishment}";
            return true;
        }

        public bool TryDirectMute(string? target, int minutes, string? reason,
            out ChatDirectMuteResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int operatorId = operatingUserIdProvider.Get();
            var operatorUser = userRepo.CachedItemById(operatorId);
            if (operatorUser is null || operatorUser.Type < UserType.StationMaster)
            {
                errmsg = "只有站长可以执行直接禁言";
                return false;
            }
            var targetUser = ResolveUser(target, out errmsg);
            if (targetUser is null)
                return false;
            if (targetUser.Id == operatorId)
            {
                errmsg = "不能禁言当前登录账号";
                return false;
            }
            if (targetUser.Type >= UserType.StationMaster)
            {
                errmsg = "站长不能被直接禁言";
                return false;
            }
            if (targetUser.Type < UserType.Member)
            {
                errmsg = "该用户当前没有聊天权限，无需禁言";
                return false;
            }
            if (minutes < 1 || minutes > 43200)
            {
                errmsg = "禁言时长需在 1 分钟到 30 天之间";
                return false;
            }

            reason = reason?.Trim() ?? "";
            if (reason.Length > MaxReasonLength)
                reason = reason[..MaxReasonLength];

            var existing = restrictionRepo.GetByUser(targetUser.Id);
            var now = DateTime.Now;
            var requestedUntil = now.AddMinutes(minutes);
            var muteUntil = existing?.MuteUntil is { } oldUntil && oldUntil > requestedUntil
                ? oldUntil
                : requestedUntil;
            int effectiveMinutes = Math.Max(1, (int)Math.Ceiling((muteUntil - now).TotalMinutes));
            restrictionRepo.Set(targetUser.Id,
                existing?.ViolationCount ?? 0,
                muteUntil);
            notificationService.ChatDirectMute(targetUser.Id, effectiveMinutes);
            string reasonText = reason.Length > 0 ? $"；原因：{reason}" : "";
            opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User,
                targetUser.Id, 0,
                $"站长直接禁言{targetUser.Name}（{targetUser.Id}）至{muteUntil:yyyy-MM-dd HH:mm}，私聊与组内群发同时生效{reasonText}");
            result = new ChatDirectMuteResult(
                targetUser.Id, targetUser.Name ?? $"用户{targetUser.Id}",
                muteUntil.ToString("yyyy-MM-dd HH:mm"), effectiveMinutes);
            return true;
        }

        public bool TryUnmute(string? target,
            out ChatDirectMuteResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int operatorId = operatingUserIdProvider.Get();
            var operatorUser = userRepo.CachedItemById(operatorId);
            if (operatorUser is null || operatorUser.Type < UserType.StationMaster)
            {
                errmsg = "只有站长可以解除禁言";
                return false;
            }
            var targetUser = ResolveUser(target, out errmsg);
            if (targetUser is null)
                return false;
            if (targetUser.Id == operatorId)
            {
                errmsg = "不能对当前登录账号执行该操作";
                return false;
            }
            if (targetUser.Type >= UserType.StationMaster)
            {
                errmsg = "站长不处于禁言状态";
                return false;
            }
            var existing = restrictionRepo.GetByUser(targetUser.Id);
            if (existing is null || existing.MuteUntil is null || existing.MuteUntil <= DateTime.Now)
            {
                errmsg = "该用户当前未被禁言";
                return false;
            }
            restrictionRepo.Set(targetUser.Id, existing.ViolationCount, null);
            notificationService.ChatUnmute(targetUser.Id);
            opRecordRepo.Record(OpRecordOpType.EditImportant, OpRecordTargetType.User,
                targetUser.Id, 0,
                $"站长解除了{targetUser.Name}（{targetUser.Id}）的禁言，私聊与组内群发恢复发言权限");
            result = new ChatDirectMuteResult(
                targetUser.Id, targetUser.Name ?? $"用户{targetUser.Id}", "", 0);
            return true;
        }

        private User? ResolveUser(string? target, out string? errmsg)
        {
            target = (target ?? "").Trim();
            if (target.Length == 0)
            {
                errmsg = "请输入目标用户ID或用户名";
                return null;
            }
            User? user = null;
            if (int.TryParse(target, out int id))
                user = userRepo.All.FirstOrDefault(x => x.Id == id && !x.Deleted);
            if (user is null && !target.All(char.IsDigit))
                user = userRepo.All.FirstOrDefault(x => x.Name == target && !x.Deleted);
            if (user is null)
            {
                errmsg = "找不到指定用户";
                return null;
            }
            errmsg = null;
            return user;
        }

        private bool IsFormalMember(int groupId, int userId)
            => userToGroupRepo.Existing.Any(x => x.GroupId == groupId
                && x.UserId == userId && x.Type == UserToGroupType.Member);

        private static string UserName(string? name, bool? deleted, int id)
        {
            if (string.IsNullOrWhiteSpace(name))
                return $"用户{id}";
            return deleted == true ? $"{name}（已注销）" : name;
        }

        private static string Snapshot(string? content, ChatAttachmentType? attachmentType, string? displayName)
        {
            string text = content?.Trim() ?? "";
            if (attachmentType == ChatAttachmentType.Image)
                text = "[图片]" + (string.IsNullOrEmpty(text) ? "" : " " + text);
            else if (attachmentType == ChatAttachmentType.File)
                text = "[文件：" + (displayName ?? "未命名") + "]" + (string.IsNullOrEmpty(text) ? "" : " " + text);
            if (string.IsNullOrEmpty(text))
                text = "[空消息]";
            return text.Length > ChatReport.contentMaxLength
                ? text[..ChatReport.contentMaxLength]
                : text;
        }
    }

    public class ChatModerationStatus(
        bool canChat, bool muted, string muteUntil, int violationCount)
    {
        public bool CanChat { get; set; } = canChat;
        public bool Muted { get; set; } = muted;
        public string MuteUntil { get; set; } = muteUntil;
        public int ViolationCount { get; set; } = violationCount;
    }

    public class ChatReportListResult(
        List<ChatReportItem> items, int totalCount, int pendingCount)
    {
        public List<ChatReportItem> Items { get; set; } = items;
        public int TotalCount { get; set; } = totalCount;
        public int PendingCount { get; set; } = pendingCount;
    }

    public class ChatDirectMuteResult(
        int userId, string name, string muteUntil, int minutes)
    {
        public int UserId { get; set; } = userId;
        public string Name { get; set; } = name;
        public string MuteUntil { get; set; } = muteUntil;
        public int Minutes { get; set; } = minutes;
    }

    public class ChatReportItem(
        int id, int reporterUserId, string reporterName,
        int targetUserId, string targetName, UserType targetType,
        ChatReportMessageKind messageKind, int messageId,
        int groupId, string groupName, string content,
        string reason, ChatReportStatus status, string created,
        string handledAt, string punishmentText, int violationCount,
        int targetViolationCount)
    {
        public int Id { get; set; } = id;
        public int ReporterUserId { get; set; } = reporterUserId;
        public string ReporterName { get; set; } = reporterName;
        public int TargetUserId { get; set; } = targetUserId;
        public string TargetName { get; set; } = targetName;
        public UserType TargetType { get; set; } = targetType;
        public ChatReportMessageKind MessageKind { get; set; } = messageKind;
        public int MessageId { get; set; } = messageId;
        public int GroupId { get; set; } = groupId;
        public string GroupName { get; set; } = groupName;
        public string Content { get; set; } = content;
        public string Reason { get; set; } = reason;
        public ChatReportStatus Status { get; set; } = status;
        public string Created { get; set; } = created;
        public string HandledAt { get; set; } = handledAt;
        public string PunishmentText { get; set; } = punishmentText;
        public int ViolationCount { get; set; } = violationCount;
        public int TargetViolationCount { get; set; } = targetViolationCount;
    }
}
