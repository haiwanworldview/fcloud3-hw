using System.Text.RegularExpressions;
using FCloud3.Entities.Messages;
using FCloud3.Entities.Sys;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Repos.Sys;
using FCloud3.Entities.Identities;

namespace FCloud3.Services.Messages
{
    public class NotificationService(
        NotificationRepo notificationRepo,
        CommentRepo commentRepo,
        UserGroupRepo userGroupRepo,
        UserRepo userRepo,
        WikiItemRepo wikiItemRepo,
        OpRecordRepo opRecordRepo,
        ChatMessageRepo chatMessageRepo,
        ChatMessageExtraRepo chatMessageExtraRepo,
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        ChatReportRepo chatReportRepo,
        UserConfigRepo userConfigRepo,
        IOperatingUserIdProvider operatingUserIdProvider
        )
    {
        public NotifViewResult View(int skip)
        {
            var toView = notificationRepo.TakeRange(skip, 20).ToList();
            var items = GetViewItem(toView);
            var count = notificationRepo.MineVisible.Count();
            return new(items, count);
        }
        private List<NotifViewItem> GetViewItem(List<Notification> models)
        {
            var relatedCommentIds = models
                .Where(x => x.Type == NotifType.CommentWiki || x.Type == NotifType.CommentWikiReply
                    || x.Type == NotifType.CommentMention
                    || x.Type == NotifType.WikiReport || x.Type == NotifType.WikiReminder || x.Type == NotifType.CommentReport)
                .Select(x => x.Param2).ToList();
            var relatedComments = commentRepo.GetRangeByIds(relatedCommentIds).ToList();
            var relatedGroupIds = models
                .Where(x => x.Type == NotifType.UserGroupInvite
                    || x.Type == NotifType.GroupJoinRequest
                    || x.Type == NotifType.GroupJoinResult
                    || x.Type == NotifType.GroupMention
                    || x.Type == NotifType.GroupChat)
                .Select(x => x.Param1) //param1就是groupId
                .ToList();
            var relatedGroups = userGroupRepo
                .GetRangeByIds(relatedGroupIds)
                .Select(x => new { x.Id, x.Name, x.OwnerUserId }).ToList();
            var privateMessageIds = models
                .Where(x => x.Type == NotifType.PrivateChat)
                .Select(x => x.Param2)
                .Distinct()
                .ToList();
            var privateMessages = chatMessageRepo.Existing
                .Where(x => privateMessageIds.Contains(x.Id))
                .ToDictionary(x => x.Id);
            var privateExtras = chatMessageExtraRepo.GetByMessageIds(privateMessageIds);
            var groupMessageIds = models
                .Where(x => x.Type == NotifType.GroupChat)
                .Select(x => x.Param2)
                .Distinct()
                .ToList();
            var groupMessages = groupMessageRepo.Existing
                .Where(x => groupMessageIds.Contains(x.Id))
                .ToDictionary(x => x.Id);
            var groupExtras = groupMessageExtraRepo.GetByMessageIds(groupMessageIds);
            var chatReportIds = models
                .Where(x => x.Type == NotifType.ChatReport
                    || x.Type == NotifType.ChatReportResult
                    || x.Type == NotifType.ChatPunishment)
                .Select(x => x.Param1)
                .Distinct()
                .ToList();
            var chatReports = chatReportRepo.Existing
                .Where(x => chatReportIds.Contains(x.Id))
                .ToDictionary(x => x.Id);
            var curUid = operatingUserIdProvider.Get();
            var curType = userRepo.CachedItemById(curUid)?.Type ?? UserType.Tourist;

            var senderIds = models.Select(x => x.Sender).Distinct().ToList();
            var senders = userRepo.All.Where(x => senderIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted }).ToList();
            return models.ConvertAll(x =>
            {
                var senderId = x.Sender;
                var senderInfo = senders.FirstOrDefault(s => s.Id == senderId);
                var senderName = senderInfo is null ? "" : (senderInfo.Deleted ? $"{senderInfo.Name}（已注销）" : (senderInfo.Name ?? ""));
                if(x.Type == NotifType.WikiReminder)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    var reminderId = x.Param2;
                    var reminder = relatedComments.Find(c => c.Id == reminderId);
                    var reminderBrief = reminder?.Content ?? "";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        wikiId, wikiTitle, reminderId, reminderBrief);
                }
                if(x.Type == NotifType.WikiReport)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    var reportId = x.Param2;
                    string reportBrief;
                    var report = relatedComments.Find(c => c.Id == reportId);
                    if (report is null || report.IsHidden())
                        reportBrief = "<举报内容已删除>";
                    else
                    {
                        reportBrief = report.Content ?? "";
                        if (reportBrief.Length > 50)
                            reportBrief = reportBrief[..50] + "...";
                    }
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName, wikiId, wikiTitle, reportId, reportBrief);
                }
                if(x.Type == NotifType.CommentWiki || x.Type == NotifType.CommentWikiReply
                    || x.Type == NotifType.CommentMention)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    var cmtId = x.Param2;
                    string cmtBrief;
                    var cmt = relatedComments.Find(c => c.Id == cmtId);
                    if (cmt is null || cmt.IsHidden())
                        cmtBrief = "<该评论已被删除>";
                    else
                    {
                        cmtBrief = cmt.Content ?? "";
                        if (cmtBrief.Length > 20)
                            cmtBrief = cmtBrief[..20] + "...";
                    }
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName, wikiId, wikiTitle, cmtId, cmtBrief);
                }
                if(x.Type == NotifType.UserGroupInvite)
                {
                    var groupId = x.Param1;
                    var groupName = relatedGroups.Find(x => x.Id==groupId)?.Name ?? "";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName, groupId, groupName);
                }
                if (x.Type == NotifType.GroupMention)
                {
                    var gid = x.Param1;
                    var groupName = relatedGroups.Find(g => g.Id == gid)?.Name ?? "";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        gid, groupName, x.Param2, "在组内群发中@了你");
                }
                if (x.Type == NotifType.GroupJoinRequest)
                {
                    var gid = x.Param1;
                    var group = relatedGroups.Find(g => g.Id == gid);
                    var groupName = group?.Name ?? "";
                    //只有该组组长（当前查看者本人）可以处理申请
                    bool canAnswer = group is not null && group.OwnerUserId == curUid;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        gid, groupName, x.Param2, senderName ?? "", canAnswer);
                }
                if (x.Type == NotifType.MemberApply)
                {
                    //只有超管可以处理会员申请
                    bool canAnswer = curType >= UserType.SuperAdmin;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        0, "", x.Param2, senderName ?? "", canAnswer);
                }
                if (x.Type == NotifType.GroupJoinResult)
                {
                    var gid = x.Param1;
                    var groupName = relatedGroups.Find(g => g.Id == gid)?.Name ?? "";
                    var accept = x.Param2 == 1;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        gid, groupName, x.Param2, accept ? "已同意" : "已拒绝");
                }
                if (x.Type == NotifType.MemberApplyResult)
                {
                    var accept = x.Param2 == 1;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        0, "", x.Param2, accept ? "已同意" : "已拒绝");
                }
                if (x.Type == NotifType.RecentActivityRequest)
                {
                    var targetUserId = x.Param1;
                    var targetName = UserName(targetUserId);
                    //站长本人处理最近动态查看申请
                    bool canAnswer = curType == UserType.StationMaster;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        targetUserId, targetName, x.Param2, "", canAnswer);
                }
                if (x.Type == NotifType.RecentActivityResult)
                {
                    var targetUserId = x.Param1;
                    var targetName = UserName(targetUserId);
                    var accept = x.Param2 == 1;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        targetUserId, targetName, x.Param2, accept ? "已同意" : "已拒绝");
                }
                if (x.Type == NotifType.CommentReport)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    var report = relatedComments.Find(c => c.Id == x.Param2);
                    var target = report is null ? null : commentRepo.All.FirstOrDefault(c => c.Id == report.TargetObjId);
                    var targetBrief = target?.Content ?? "";
                    if (targetBrief.Length > 40)
                        targetBrief = targetBrief[..40] + "...";
                    var reportBrief = report?.Content ?? "";
                    if (reportBrief.Length > 60)
                        reportBrief = reportBrief[..60] + "...";
                    var detail = $"原评论：{targetBrief}；举报理由：{reportBrief}";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        wikiId, wikiTitle, x.Param2, detail);
                }
                if (x.Type == NotifType.ViolationReview)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        wikiId, wikiTitle, 0, "", curType >= UserType.Admin);
                }
                if (x.Type == NotifType.ViolationResult)
                {
                    var wikiId = x.Param1;
                    var wikiTitle = wikiItemRepo.CachedItemById(x.Param1)?.Title ?? "";
                    var accepted = x.Param2 == 1;
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        wikiId, wikiTitle, x.Param2, accepted ? "已消除" : "已退回重新更改");
                }
                if (x.Type == NotifType.PrivateChat)
                {
                    var messageId = x.Param2;
                    var message = privateMessages.GetValueOrDefault(messageId);
                    var preview = message is null
                        ? "消息已删除"
                        : Preview(message.Content, privateExtras.GetValueOrDefault(messageId));
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        senderId, senderName, messageId, preview);
                }
                if (x.Type == NotifType.GroupChat)
                {
                    var gid = x.Param1;
                    var groupName = relatedGroups.Find(g => g.Id == gid)?.Name ?? "";
                    var messageId = x.Param2;
                    var message = groupMessages.GetValueOrDefault(messageId);
                    var preview = message is null
                        ? "消息已删除"
                        : Preview(message.Content, groupExtras.GetValueOrDefault(messageId));
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        gid, groupName, messageId, preview);
                }
                if (x.Type == NotifType.ChatReport)
                {
                    var report = chatReports.GetValueOrDefault(x.Param1);
                    var targetName = report is null ? "" : UserName(report.TargetUserId);
                    var kindText = report?.MessageKind == ChatReportMessageKind.Group ? "组内群发" : "私聊";
                    var detail = report is null
                        ? "举报记录已删除"
                        : $"{kindText}｜被举报人：{targetName}｜理由：{report.Reason}";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        x.Param1, "聊天举报", 0, detail, curType >= UserType.SuperAdmin);
                }
                if (x.Type == NotifType.ChatReportResult)
                {
                    var report = chatReports.GetValueOrDefault(x.Param1);
                    var accepted = report?.Status == ChatReportStatus.Valid;
                    var duplicate = report?.Status == ChatReportStatus.Duplicate;
                    var result = duplicate
                        ? "该消息已有有效处罚，本次未重复处罚"
                        : accepted ? $"举报属实，已处罚：{report?.PunishmentText}" : "举报未通过";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        x.Param1, "聊天举报结果", x.Param2, result);
                }
                if (x.Type == NotifType.ChatPunishment)
                {
                    var report = chatReports.GetValueOrDefault(x.Param1);
                    var punishment = report?.PunishmentText
                        ?? (x.Param2 > 0 ? $"直接禁言 {DurationText(x.Param2)}" : "聊天违规处罚");
                    var countText = report is not null
                        ? $"（第{report.ViolationCount}次违规）"
                        : (x.Param2 > 0 ? "（私聊与组内群发同时生效）" : "");
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        x.Param1, punishment, x.Param2, countText);
                }
                if (x.Type == NotifType.ChatUnmute)
                {
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        x.Param1, "禁言已解除", x.Param2, "你已恢复私聊与组内群发发言权限");
                }
                if (x.Type == NotifType.PasswordReset)
                {
                    int resetUserId = x.Param1;
                    var resetLog = opRecordRepo.All
                        .Where(r => !r.Deleted
                            && r.TargetType == OpRecordTargetType.User
                            && r.ObjA == resetUserId
                            && r.Content != null
                            && r.Content.Contains("已经使用[")
                            && r.Content.Contains("]重置密码")
                            && r.Created <= x.Created)
                        .OrderByDescending(r => r.Created)
                        .FirstOrDefault();
                    string resetText = resetLog?.Content
                        ?? $"用户[{UserName(resetUserId)}][{resetUserId}]已经使用[绑定的邮箱]重置密码。";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        resetUserId, UserName(resetUserId), 0, resetText);
                }
                if (x.Type == NotifType.HighRiskAction)
                {
                    var kind = x.Param1;
                    var action = HighRiskActionKind.Text(kind);
                    var objId = x.Param2;
                    string objText = "";
                    string senderText = senderName ?? $"ID:{senderId}";
                    if (kind == HighRiskActionKind.DeleteWiki || kind == HighRiskActionKind.TransferWiki)
                    {
                        var wiki = wikiItemRepo.All.FirstOrDefault(w => w.Id == objId);
                        var title = wiki?.Title ?? "";
                        if (kind == HighRiskActionKind.DeleteWiki)
                        {
                            var ownerName = UserName(wiki?.OwnerUserId ?? 0);
                            action = $"{senderText}删除了{ownerName}的“{title}”（ID:{objId}）";
                        }
                        else
                        {
                            var (oldOwnerId, newOwnerId) = TransferOwners(objId, x.Created);
                            var oldOwnerName = UserName(oldOwnerId);
                            var newOwnerName = UserName(newOwnerId);
                            action = $"{senderText}将{oldOwnerName}的“{title}”（ID:{objId}）转让给了{newOwnerName}";
                        }
                    }
                    else if (kind == HighRiskActionKind.TransferGroup || kind == HighRiskActionKind.DissolveGroup)
                        objText = userGroupRepo.All.Where(g => g.Id == objId).Select(g => g.Name).FirstOrDefault() ?? "";
                    return new NotifViewItem(x.Id, x.Read, x.Created, x.Type, senderId, senderName,
                        kind, action, objId, objText);
                }
                throw new NotImplementedException();
            });
        }
        public int UnreadCount() => notificationRepo.MineUnreadLoud.Count();
        public void MarkRead(int id) => notificationRepo.MarkRead(id);
        public void MarkAllRead() => notificationRepo.MarkAllRead();

        /// <summary>
        /// 在私聊窗口把某位用户发来的消息标为已读时，同步读掉通知中心里的私聊通知
        /// </summary>
        public void MarkPrivateChatRead(int senderUserId)
        {
            if (senderUserId <= 0)
                return;
            notificationRepo.MarkPrivateChatRead(senderUserId);
        }


        public void CommentWiki(int wikiId, int commentId, int wikiOwner = 0)
        {
            if (wikiOwner == 0)
            {
                var wiki = wikiItemRepo.CachedItemById(wikiId) ?? throw new Exception("找不到指定词条");
                wikiOwner = wiki.OwnerId;
            }
            var sender = operatingUserIdProvider.Get();
            if (sender == wikiOwner)
                return;
            Notification notif = new()
            {
                Sender = sender,
                Type = NotifType.CommentWiki,
                Receiver = wikiOwner,
                Param1 = wikiId,
                Param2 = commentId,
                Read = false
            };
            notificationRepo.Add(notif);
        }
        public void CommentWikiReply(int wikiId, int commentId, int replyTo)
        {
            var sender = operatingUserIdProvider.Get();
            var targetCmtOwner = commentRepo.Existing.Where(x=>x.Id == replyTo).Select(x=>x.CreatorUserId).FirstOrDefault();
            if (sender == targetCmtOwner)
                return;
            Notification notif = new()
            {
                Sender = sender,
                Type = NotifType.CommentWikiReply,
                Receiver = targetCmtOwner,
                Param1 = wikiId,
                Param2 = commentId,
                Read = false
            };
            notificationRepo.Add(notif);
        }
        /// <summary>
        /// 评论中被@：给每个被提及的用户发送通知，Param1=词条Id，Param2=评论Id
        /// </summary>
        public void CommentMention(int wikiId, int commentId, List<int> mentionedUserIds)
        {
            var sender = operatingUserIdProvider.Get();
            foreach (var uid in mentionedUserIds.Distinct())
            {
                if (uid <= 0 || uid == sender)
                    continue;
                Notification notif = new()
                {
                    Sender = sender,
                    Type = NotifType.CommentMention,
                    Receiver = uid,
                    Param1 = wikiId,
                    Param2 = commentId,
                    Read = false
                };
                notificationRepo.Add(notif);
            }
        }
        /// <summary>
        /// 词条被举报：给所有管理员及超管发送通知
        /// </summary>
        public void WikiReport(int wikiId, int reportId)
        {
            var sender = operatingUserIdProvider.Get();
            var admins = userRepo.Existing
                .Where(x => x.Type >= UserType.Admin)
                .Select(x => x.Id)
                .ToList();
            foreach (var adminId in admins)
            {
                if (adminId == sender)
                    continue;
                notificationRepo.Add(new Notification()
                {
                    Sender = sender,
                    Type = NotifType.WikiReport,
                    Receiver = adminId,
                    Param1 = wikiId,
                    Param2 = reportId,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 词条违规提醒：给词条所有者与创建人发送通知
        /// </summary>
        public void WikiReminder(int wikiId, int reminderId)
        {
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId && !x.Deleted);
            if (wiki is null)
                return;
            var sender = operatingUserIdProvider.Get();
            var receivers = new List<int> { wiki.OwnerUserId, wiki.CreatorUserId };
            foreach (var uid in receivers.Distinct())
            {
                if (uid <= 0 || uid == sender)
                    continue;
                var target = userRepo.All.FirstOrDefault(x => x.Id == uid && !x.Deleted);
                if (target is null)
                    continue;
                notificationRepo.Add(new Notification()
                {
                    Sender = sender,
                    Type = NotifType.WikiReminder,
                    Receiver = uid,
                    Param1 = wikiId,
                    Param2 = reminderId,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 评论被举报：给所有管理员及超管发送通知
        /// </summary>
        public void CommentReport(int wikiId, int reportId)
        {
            var sender = operatingUserIdProvider.Get();
            var admins = userRepo.Existing
                .Where(x => x.Type >= UserType.Admin)
                .Select(x => x.Id)
                .ToList();
            foreach (var adminId in admins)
            {
                if (adminId == sender)
                    continue;
                notificationRepo.Add(new Notification()
                {
                    Sender = sender,
                    Type = NotifType.CommentReport,
                    Receiver = adminId,
                    Param1 = wikiId,
                    Param2 = reportId,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 聊天举报提交：通知所有超管及站长核实
        /// </summary>
        public void ChatReportSubmitted(ChatReport report)
        {
            var sender = operatingUserIdProvider.Get();
            var reviewers = userRepo.Existing
                .Where(x => x.Type >= UserType.SuperAdmin)
                .Select(x => x.Id)
                .ToList();
            foreach (var reviewerId in reviewers)
            {
                if (reviewerId == sender)
                    continue;
                notificationRepo.Add(new Notification
                {
                    Sender = sender,
                    Type = NotifType.ChatReport,
                    Receiver = reviewerId,
                    Param1 = report.Id,
                    Param2 = 0,
                    Read = false
                });
            }
        }

        public void ChatReportHandled(ChatReport report)
        {
            var sender = operatingUserIdProvider.Get();
            if (report.ReporterUserId <= 0 || report.ReporterUserId == sender)
                return;
            notificationRepo.Add(new Notification
            {
                Sender = sender,
                Type = NotifType.ChatReportResult,
                Receiver = report.ReporterUserId,
                Param1 = report.Id,
                Param2 = report.Status == ChatReportStatus.Valid ? 1 : 0,
                Read = false
            });
        }

        public void ChatDirectMute(int targetUserId, int minutes)
        {
            var sender = operatingUserIdProvider.Get();
            if (targetUserId <= 0 || targetUserId == sender)
                return;
            notificationRepo.Add(new Notification
            {
                Sender = sender,
                Type = NotifType.ChatPunishment,
                Receiver = targetUserId,
                Param1 = 0,
                Param2 = minutes,
                Read = false
            });
        }

        public void ChatUnmute(int targetUserId)
        {
            var sender = operatingUserIdProvider.Get();
            if (targetUserId <= 0 || targetUserId == sender)
                return;
            notificationRepo.Add(new Notification
            {
                Sender = sender,
                Type = NotifType.ChatUnmute,
                Receiver = targetUserId,
                Param1 = 0,
                Param2 = 0,
                Read = false
            });
        }

        public void ChatPunishment(ChatReport report)
        {
            var sender = operatingUserIdProvider.Get();
            if (report.TargetUserId <= 0 || report.TargetUserId == sender)
                return;
            notificationRepo.Add(new Notification
            {
                Sender = sender,
                Type = NotifType.ChatPunishment,
                Receiver = report.TargetUserId,
                Param1 = report.Id,
                Param2 = report.ViolationCount,
                Read = false
            });
        }

        /// <summary>该用户是否把与某人的私聊设为免打扰</summary>
        private bool IsChatMuted(int userId, int peerUserId)
            => userConfigRepo.GetIntListForUser(userId, UserConfigType.MutedChats)
                .Contains(peerUserId);

        /// <summary>该用户是否把某个用户组群聊设为免打扰</summary>
        private bool IsGroupMuted(int userId, int groupId)
            => userConfigRepo.GetIntListForUser(userId, UserConfigType.MutedGroupChats)
                .Contains(groupId);

        private static string DurationText(int minutes)
        {
            if (minutes >= 1440 && minutes % 1440 == 0)
                return $"{minutes / 1440} 天";
            if (minutes >= 60 && minutes % 60 == 0)
                return $"{minutes / 60} 小时";
            return $"{minutes} 分钟";
        }

        private static bool IsSticker(string? content)
            => Regex.IsMatch((content ?? "").Trim(), @"^\[表情:[^\]]+\]$");

        private static string Preview(string? content, ChatMessageExtra? extra)
        {
            if (IsSticker(content))
                return "[表情]";
            var text = (content ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (text.Length > 0)
                return text.Length > 40 ? text[..40] + "..." : text;
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "[新消息]";
        }

        private static string Preview(string? content, GroupMessageExtra? extra)
        {
            if (IsSticker(content))
                return "[表情]";
            var text = (content ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (text.Length > 0)
                return text.Length > 40 ? text[..40] + "..." : text;
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "[新消息]";
        }

        /// <summary>
        /// 高危操作：给所有管理/超管发通知（不发给操作者本人）
        /// </summary>
        private string UserName(int uid)
        {
            if (uid <= 0) return "未知用户";
            var u = userRepo.All.FirstOrDefault(x => x.Id == uid);
            if (u is null) return $"ID:{uid}";
            return u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? $"ID:{uid}");
        }

        /// <summary>
        /// 转让通知渲染时取通知发生时的原拥有者与新拥有者：
        /// 最新一条转让记录的目标用户是新拥有者，上一条转让记录的目标用户是原拥有者；
        /// 若此前没有转让记录，原拥有者为词条创建者
        /// </summary>
        private (int oldOwner, int newOwner) TransferOwners(int wikiId, DateTime notificationTime)
        {
            var transfers = opRecordRepo.All
                .Where(x => !x.Deleted
                    && x.OpType == OpRecordOpType.EditImportant
                    && x.TargetType == OpRecordTargetType.WikiItem
                    && x.ObjA == wikiId
                    && x.ObjB > 0
                    && x.Content != null && x.Content.Contains("转让给")
                    && x.Created <= notificationTime)
                .OrderByDescending(x => x.Id)
                .Select(x => x.ObjB)
                .ToList();
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId);
            if (transfers.Count == 0)
                return (wiki?.CreatorUserId ?? 0, wiki?.OwnerUserId ?? 0);
            var newOwner = transfers[0];
            var oldOwner = transfers.Count > 1 ? transfers[1] : (wiki?.CreatorUserId ?? 0);
            return (oldOwner, newOwner);
        }

        public void HighRiskAction(int kind, int objectId = 0)
        {
            var sender = operatingUserIdProvider.Get();
            var admins = userRepo.Existing
                .Where(x => x.Type >= UserType.Admin)
                .Select(x => x.Id)
                .ToList();
            foreach (var adminId in admins)
            {
                if (adminId == sender)
                    continue;
                notificationRepo.Add(new Notification()
                {
                    Sender = sender,
                    Type = NotifType.HighRiskAction,
                    Receiver = adminId,
                    Param1 = kind,
                    Param2 = objectId,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 自助重置密码：给所有管理/超管发通知
        /// </summary>
        public void PasswordReset(int userId)
        {
            var admins = userRepo.Existing
                .Where(x => x.Type >= UserType.Admin)
                .Select(x => x.Id)
                .ToList();
            foreach (var adminId in admins)
            {
                notificationRepo.Add(new Notification()
                {
                    Sender = 0,
                    Type = NotifType.PasswordReset,
                    Receiver = adminId,
                    Param1 = userId,
                    Param2 = 0,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 指定用户是否有未处理的入组申请
        /// </summary>
        public bool HasPendingGroupJoin(int groupId, int userId)
        {
            return notificationRepo.All.Any(x => !x.Deleted
                && x.Type == NotifType.GroupJoinRequest
                && x.Sender == userId && x.Param1 == groupId);
        }
        /// <summary>
        /// 指定用户是否有未处理的会员申请
        /// </summary>
        public bool HasPendingMemberApply(int userId)
        {
            return notificationRepo.All.Any(x => !x.Deleted
                && x.Type == NotifType.MemberApply
                && x.Sender == userId);
        }

        /// <summary>
        /// 组内群发中被@：只给被提及的正式成员发送通知
        /// </summary>
        public void GroupMention(int groupId, int messageId, List<int> mentionedUserIds)
        {
            var sender = operatingUserIdProvider.Get();
            foreach (var uid in mentionedUserIds.Distinct())
            {
                if (uid <= 0 || uid == sender)
                    continue;
                //@我 属于强提醒：即使该群已免打扰，也照常进入通知中心
                notificationRepo.Add(new Notification()
                {
                    Sender = sender,
                    Type = NotifType.GroupMention,
                    Receiver = uid,
                    Param1 = groupId,
                    Param2 = messageId,
                    Read = false
                });
            }
        }

        /// <summary>
        /// 私聊新消息：只给接收人发通知，Param1=发送人，Param2=私聊消息ID
        /// </summary>
        public void PrivateChat(int receiverId, int messageId)
        {
            var sender = operatingUserIdProvider.Get();
            if (receiverId <= 0 || receiverId == sender)
                return;
            //接收者把该私聊设为免打扰时，不进入通知中心
            if (IsChatMuted(receiverId, sender))
                return;
            notificationRepo.Add(new Notification
            {
                Sender = sender,
                Type = NotifType.PrivateChat,
                Receiver = receiverId,
                Param1 = sender,
                Param2 = messageId,
                Read = false
            });
        }

        /// <summary>
        /// 群聊新消息：给除发送人和已被@提醒的成员外的正式成员发通知
        /// Param1=用户组，Param2=群聊消息ID
        /// </summary>
        public void GroupChat(int groupId, int messageId,
            IEnumerable<int> receiverIds, IEnumerable<int> mentionedUserIds)
        {
            var sender = operatingUserIdProvider.Get();
            var skip = new HashSet<int>(mentionedUserIds) { sender };
            foreach (var uid in receiverIds.Distinct())
            {
                if (uid <= 0 || skip.Contains(uid))
                    continue;
                //免打扰的群：普通消息只记静默未读，不提示
                var muted = IsGroupMuted(uid, groupId);
                notificationRepo.Add(new Notification
                {
                    Sender = sender,
                    Type = NotifType.GroupChat,
                    Receiver = uid,
                    Param1 = groupId,
                    Param2 = messageId,
                    Read = false,
                    Silent = muted
                });
            }
        }

        public void UserGroupInvite(int groupId, int invitedUser)
        {
            var sender = operatingUserIdProvider.Get();
            Notification notif = new()
            {
                Sender = sender,
                Type = NotifType.UserGroupInvite,
                Receiver = invitedUser,
                Param1 = groupId,
                Param2 = 0,
                Read = false
            };
            notificationRepo.Add(notif);
        }


        public static class HighRiskActionKind
        {
            public const int Deactivate = 1;
            public const int DeleteWiki = 2;
            public const int TransferGroup = 3;
            public const int ExportWikis = 4;
            public const int TransferWiki = 5;
            public const int DissolveGroup = 6;
            public static string Text(int kind)
            {
                return kind switch
                {
                    Deactivate => "注销了账户",
                    DeleteWiki => "删除了词条",
                    TransferGroup => "转让了用户组",
                    ExportWikis => "导出了词条",
                    TransferWiki => "转让了词条",
                    DissolveGroup => "解散了用户组",
                    _ => "执行了高危操作"
                };
            }
        }

        public class NotifViewResult(List<NotifViewItem> items, int totalCount)
        {
            public List<NotifViewItem> Items { get; set; } = items;
            public int TotalCount { get; set; } = totalCount;
        }
        public class NotifViewItem(
            int id, bool read, DateTime time, NotifType type, int senderId, string? senderName,
            int param1, string? param1Text, int param2 = 0, string? param2Text = "",
            bool canAnswer = false)
        {
            public int Id { get; set; } = id;
            public bool Read { get; set; } = read;
            public string Time { get; set; } = time.ToString("yyyy-MM-dd HH:mm");
            public NotifType Type { get; set; } = type;
            public int SId { get; set; } = senderId;
            public string? SName { get; set; } = senderName;
            public int P1 { get; set; } = param1;
            public string? P1T { get; set; } = param1Text;
            public int P2 { get; set; } = param2;
            public string? P2T { get; set; } = param2Text;
            public bool CanAnswer { get; set; } = canAnswer;
        }
    }
}
