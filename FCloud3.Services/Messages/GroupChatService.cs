using FCloud3.Entities.Files;
using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Entities.Sys;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Sys;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Files.Storage.Abstractions;
using FCloud3.Services.Identities;
using System.Text.RegularExpressions;
using System.Globalization;

namespace FCloud3.Services.Messages
{
    public class GroupChatService(
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        GroupMessageReactionRepo groupMessageReactionRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        UserRepo userRepo,
        UserConfigRepo userConfigRepo,
        FileItemRepo fileItemRepo,
        MaterialRepo materialRepo,
        WikiItemRepo wikiItemRepo,
        IStorage storage,
        NotificationRepo notificationRepo,
        NotificationService notificationService,
        ChatModerationService chatModerationService,
        IOperatingUserIdProvider operatingUserIdProvider,
        DefaultUserGroupService defaultUserGroupService,
        GroupPresenceTracker groupPresenceTracker)
    {
        public const int MaxContentLength = 512;
        public const int PageSize = 40;
        public const int MaxMentions = 20;
        public const int MaxImageBytes = 20 * 1024 * 1024;
        public const int MaxFileBytes = 200 * 1024 * 1024;
        public const int MaxVoiceBytes = 5 * 1024 * 1024;

        private static readonly HashSet<string> imageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp"
        };

        private static readonly HashSet<string> voiceExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".webm", ".opus", ".ogg", ".oga", ".mp3", ".wav", ".m4a", ".aac"
        };

        private static readonly Dictionary<string, string> mimeTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp",
            [".bmp"] = "image/bmp",
            [".pdf"] = "application/pdf",
            [".txt"] = "text/plain",
            [".zip"] = "application/zip",
            [".mp3"] = "audio/mpeg",
            [".mp4"] = "video/mp4",
            [".webm"] = "audio/webm",
            [".opus"] = "audio/opus",
            [".ogg"] = "audio/ogg",
            [".oga"] = "audio/ogg",
            [".wav"] = "audio/wav",
            [".m4a"] = "audio/mp4",
            [".aac"] = "audio/aac"
        };

        public List<GroupChatGroupItem> Groups()
        {
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
                return [];
            //默认用户组成员由等级决定，打开列表前先按当前等级校正，避免升/降级后不同步
            defaultUserGroupService.SyncUser(currentUserId);

            var groupIds = userToGroupRepo.Existing
                .Where(x => x.UserId == currentUserId && x.Type == UserToGroupType.Member)
                .Select(x => x.GroupId)
                .Distinct()
                .ToList();
            if (groupIds.Count == 0)
                return [];

            var groups = userGroupRepo.Existing
                .Where(x => groupIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.OwnerUserId, x.AvatarMaterialId })
                .ToList();
            var groupAvatarMaterialIds = groups.Select(x => x.AvatarMaterialId)
                .Where(x => x > 0).Distinct().ToList();
            var groupAvatarPaths = materialRepo.Existing
                .Where(x => groupAvatarMaterialIds.Contains(x.Id))
                .Select(x => new { x.Id, x.StorePathName })
                .ToList();

            var unreadRows = notificationRepo.MineUnread
                .Where(x => (x.Type == NotifType.GroupChat || x.Type == NotifType.GroupMention)
                    && groupIds.Contains(x.Param1))
                .Select(x => new { x.Param1, x.Type })
                .ToList();
            var unreadByGroup = unreadRows
                .GroupBy(x => x.Param1)
                .ToDictionary(x => x.Key, x => new
                {
                    Count = x.Count(),
                    Mentions = x.Count(y => y.Type == NotifType.GroupMention)
                });

            var items = new List<GroupChatGroupItem>();
            var pinnedGroupIds = userConfigRepo.GetIntList(UserConfigType.PinnedGroupChats);
            var mutedGroupIds = userConfigRepo.GetIntList(UserConfigType.MutedGroupChats);
            foreach (var group in groups)
            {
                var last = groupMessageRepo.LastOfGroup(group.Id);
                var lastExtra = last is null
                    ? null
                    : groupMessageExtraRepo.GetByMessageId(last.Id);
                var unread = unreadByGroup.GetValueOrDefault(group.Id);
                var lastSenderName = last is null
                    ? ""
                    : userRepo.GetNameById(last.CreatorUserId) ?? "";
                items.Add(new GroupChatGroupItem(
                    group.Id,
                    group.Name ?? "",
                    AvatarUrl(groupAvatarPaths.FirstOrDefault(x => x.Id == group.AvatarMaterialId)?.StorePathName)
                        ?? DefaultAvatarOf(group.Id),
                    userToGroupRepo.GetMembers(group.Id).Count,
                    Preview(last?.Content, lastExtra),
                    last?.Created.ToString("yyyy-MM-dd HH:mm") ?? "",
                    unread?.Count ?? 0,
                    unread?.Mentions ?? 0,
                    pinnedGroupIds.Contains(group.Id),
                    mutedGroupIds.Contains(group.Id),
                    lastSenderName,
                    last is not null && last.CreatorUserId == currentUserId));
            }
            return items
                .OrderByDescending(x => x.Pinned)
                .ThenByDescending(x => x.LastTime)
                .ThenBy(x => x.Name)
                .ToList();
        }

        public bool TrySetPinned(int groupId, bool pinned, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId < 0 || userGroupRepo.GetById(groupId) is null)
            {
                errmsg = "用户组不存在";
                return false;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能置顶群聊";
                return false;
            }
            if (!userConfigRepo.TogglePin(UserConfigType.PinnedGroupChats, groupId, pinned))
            {
                errmsg = "置顶状态保存失败";
                return false;
            }
            return true;
        }

        public bool TrySetMuted(int groupId, bool muted, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId < 0 || userGroupRepo.GetById(groupId) is null)
            {
                errmsg = "用户组不存在";
                return false;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能设置群聊免打扰";
                return false;
            }
            if (!userConfigRepo.TogglePin(UserConfigType.MutedGroupChats, groupId, muted))
            {
                errmsg = "免打扰状态保存失败";
                return false;
            }
            return true;
        }

        public bool TryGetHistory(int groupId, int beforeId, int afterId,
            out GroupChatHistoryResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId < 0)
            {
                errmsg = "请选择用户组";
                return false;
            }
            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "用户组不存在";
                return false;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能查看和发送组内群发";
                return false;
            }

            var query = groupMessageRepo.OfGroup(groupId);
            bool hasMore;
            List<GroupMessage> messages;
            if (afterId > 0)
            {
                messages = query.Where(x => x.Id > afterId)
                    .OrderBy(x => x.Id)
                    .Take(PageSize)
                    .ToList();
                hasMore = messages.Count >= PageSize;
            }
            else
            {
                if (beforeId > 0)
                    query = query.Where(x => x.Id < beforeId);
                messages = query.OrderByDescending(x => x.Id)
                    .Take(PageSize)
                    .ToList();
                messages.Reverse();
                hasMore = query.Count() > messages.Count;
            }

            var extras = groupMessageExtraRepo.GetByMessageIds(messages.Select(x => x.Id));
            var reactions = groupMessageReactionRepo.OfMessages(messages.Select(x => x.Id));
            var reactionsByMessage = reactions.GroupBy(x => x.GroupMessageId)
                .ToDictionary(g => g.Key, g => g.ToList());
            var members = Members(groupId, group.OwnerUserId);
            var items = messages
                .Select(x => BuildMessageItem(x, currentUserId, members, extras.GetValueOrDefault(x.Id),
                    reactionsByMessage.GetValueOrDefault(x.Id) ?? []))
                .ToList();
            var groupAvatarPath = materialRepo.GetById(group.AvatarMaterialId)?.StorePathName;
            result = new GroupChatHistoryResult(
                group.Id, group.Name ?? "",
                AvatarUrl(groupAvatarPath) ?? DefaultAvatarOf(group.Id),
                group.OwnerUserId, members, items, hasMore);
            if (afterId == 0 && beforeId == 0)
                FillUnreadSummary(result, groupId, messages);
            return true;
        }

        private const int SearchLimit = 100;

        public List<GroupChatMessageItem>? TrySearchHistory(
            int groupId, string? keyword, string? date, string? type, int senderId,
            out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId < 0)
            {
                errmsg = "请选择用户组";
                return null;
            }
            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "用户组不存在";
                return null;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能查看和发送组内群发";
                return null;
            }

            var query = groupMessageRepo.OfGroup(groupId).Where(x => !x.Deleted);
            var kw = (keyword ?? "").Trim();
            if (kw.Length > 0)
                query = query.Where(x => x.Content != null && x.Content.Contains(kw));
            if (senderId > 0)
                query = query.Where(x => x.CreatorUserId == senderId);
            if (!string.IsNullOrWhiteSpace(date)
                && DateTime.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day))
            {
                var dayStart = day.Date;
                var dayEnd = dayStart.AddDays(1);
                query = query.Where(x => x.Created >= dayStart && x.Created < dayEnd);
            }

            var messages = query.OrderByDescending(x => x.Id).Take(SearchLimit).ToList();
            var extras = groupMessageExtraRepo.GetByMessageIds(messages.Select(x => x.Id));
            IEnumerable<GroupMessage> matched = messages;
            var reactions = groupMessageReactionRepo.OfMessages(messages.Select(x => x.Id));
            var reactionsByMessage = reactions.GroupBy(x => x.GroupMessageId)
                .ToDictionary(g => g.Key, g => g.ToList());
            if (type == "image")
                matched = messages.Where(x => extras.GetValueOrDefault(x.Id)?.AttachmentType == ChatAttachmentType.Image);
            else if (type == "file")
                matched = messages.Where(x => extras.GetValueOrDefault(x.Id)?.AttachmentType == ChatAttachmentType.File);

            var members = Members(groupId, group.OwnerUserId);
            return matched
                .Select(x => BuildMessageItem(x, currentUserId, members, extras.GetValueOrDefault(x.Id),
                    reactionsByMessage.GetValueOrDefault(x.Id) ?? []))
                .ToList();
        }

        /// <summary>
        /// 用当前用户尚未读掉的群聊通知统计本次打开前的新消息概况。
        /// 通知一消息一条，被 @ 的成员只收到 GroupMention，不会被重复计数。
        /// </summary>
        private void FillUnreadSummary(GroupChatHistoryResult result, int groupId,
            List<GroupMessage> visibleMessages)
        {
            var unreadNotifications = notificationRepo.MineUnread
                .Where(x => x.Param1 == groupId
                    && (x.Type == NotifType.GroupChat || x.Type == NotifType.GroupMention))
                .Select(x => new { x.Param2, x.Type })
                .ToList();
            var messageIds = unreadNotifications
                .Select(x => x.Param2)
                .Where(x => x > 0)
                .Distinct()
                .ToList();
            if (messageIds.Count == 0)
                return;

            var existingIds = groupMessageRepo.Existing
                .Where(x => x.GroupId == groupId && messageIds.Contains(x.Id))
                .Select(x => x.Id)
                .ToList();
            if (existingIds.Count == 0)
                return;

            var existingIdSet = existingIds.ToHashSet();
            var extras = groupMessageExtraRepo.GetByMessageIds(existingIds);
            result.UnreadCount = existingIds.Count;
            result.UnreadImageCount = extras.Values
                .Count(x => x.AttachmentType == ChatAttachmentType.Image);
            result.UnreadFileCount = extras.Values
                .Count(x => x.AttachmentType == ChatAttachmentType.File);
            result.UnreadMentionCount = unreadNotifications
                .Where(x => x.Type == NotifType.GroupMention && existingIdSet.Contains(x.Param2))
                .Select(x => x.Param2)
                .Distinct()
                .Count();
            result.FirstUnreadMessageId = visibleMessages
                .Where(x => existingIdSet.Contains(x.Id))
                .Select(x => x.Id)
                .DefaultIfEmpty(0)
                .Min();
        }

        public bool TryMarkRead(int groupId, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId < 0 || userGroupRepo.GetById(groupId) is null)
            {
                errmsg = "用户组不存在";
                return false;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能标记群聊已读";
                return false;
            }
            notificationRepo.MarkGroupChatRead(groupId);
            return true;
        }

        public int UnreadCount()
        {
            if (operatingUserIdProvider.Get() <= 0)
                return 0;
            return notificationRepo.MineUnreadLoud
                .Count(x => x.Type == NotifType.GroupChat || x.Type == NotifType.GroupMention);
        }

        public bool TrySend(int groupId, string? content,
            ChatQuoteType quoteType, int quoteTargetId,
            out GroupChatMessageItem? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            if (!chatModerationService.TryEnsureCanSend(out errmsg))
                return false;
            int currentUserId = operatingUserIdProvider.Get();
            var group = ValidateGroupAndMember(groupId, currentUserId, out errmsg);
            if (group is null)
                return false;

            string text = content?.Trim() ?? "";
            if (text.Length > MaxContentLength)
            {
                errmsg = $"消息内容不能超过{MaxContentLength}个字符";
                return false;
            }
            if (!ValidateQuote(quoteType, quoteTargetId, groupId, out errmsg))
                return false;
            if (text.Length == 0 && quoteType == ChatQuoteType.None)
            {
                errmsg = "消息内容不能为空";
                return false;
            }

            var members = Members(groupId, group.OwnerUserId);
            var mentionedIds = FindMentions(text, members, currentUserId);
            var message = new GroupMessage()
            {
                GroupId = groupId,
                Content = text,
                MentionedUserIds = mentionedIds.Count == 0
                    ? null
                    : string.Join(",", mentionedIds)
            };
            int messageId = groupMessageRepo.Add(message);
            GroupMessageExtra? extra = null;
            if (quoteType != ChatQuoteType.None)
            {
                extra = new GroupMessageExtra
                {
                    GroupMessageId = messageId,
                    AttachmentType = ChatAttachmentType.None,
                    QuoteType = quoteType,
                    QuoteTargetId = quoteTargetId
                };
                groupMessageExtraRepo.Add(extra);
            }
            result = BuildMessageItem(message, currentUserId, members, extra, []);
            notificationService.GroupChat(groupId, messageId, members.Select(x => x.Id), mentionedIds);
            if (mentionedIds.Count > 0)
                notificationService.GroupMention(groupId, messageId, mentionedIds);
            return true;
        }

        public bool TrySendAttachment(
            int groupId,
            string? content,
            string? displayName,
            long byteCount,
            Stream stream,
            ChatQuoteType quoteType,
            int quoteTargetId,
            out GroupChatMessageItem? result,
            out string? errmsg)
        {
            result = null;
            errmsg = null;
            if (!chatModerationService.TryEnsureCanSend(out errmsg))
                return false;
            int currentUserId = operatingUserIdProvider.Get();
            var group = ValidateGroupAndMember(groupId, currentUserId, out errmsg);
            if (group is null)
                return false;

            string text = content?.Trim() ?? "";
            if (text.Length > MaxContentLength)
            {
                errmsg = $"消息内容不能超过{MaxContentLength}个字符";
                return false;
            }
            if (!ValidateQuote(quoteType, quoteTargetId, groupId, out errmsg))
                return false;

            string safeName = SafeFileName(displayName);
            string extension = Path.GetExtension(safeName);
            if (string.IsNullOrWhiteSpace(extension))
            {
                errmsg = "请勿上传没有扩展名的文件";
                return false;
            }
            bool isImage = imageExtensions.Contains(extension);
            bool isVoice = !isImage && voiceExtensions.Contains(extension);
            int limit = isImage ? MaxImageBytes : isVoice ? MaxVoiceBytes : MaxFileBytes;
            if (byteCount <= 0)
            {
                errmsg = "文件为空，无法发送";
                return false;
            }
            if (byteCount > limit || byteCount > int.MaxValue)
            {
                errmsg = isImage
                    ? $"图片不能超过{MaxImageBytes / 1024 / 1024}MB"
                    : isVoice
                        ? $"语音不能超过{MaxVoiceBytes / 1024 / 1024}MB"
                        : $"文件不能超过{MaxFileBytes / 1024 / 1024}MB";
                return false;
            }

            ChatAttachmentType attachmentType = isImage
                ? ChatAttachmentType.Image
                : isVoice ? ChatAttachmentType.Voice : ChatAttachmentType.File;

            string storePathName = $"groupchat/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            if (!storage.Save(stream, storePathName, out errmsg))
                return false;

            var message = new GroupMessage()
            {
                GroupId = groupId,
                Content = text,
                MentionedUserIds = MentionIds(text, groupId, group.OwnerUserId, currentUserId)
            };
            int messageId = groupMessageRepo.Add(message);
            var extra = new GroupMessageExtra
            {
                GroupMessageId = messageId,
                AttachmentType = attachmentType,
                StorePathName = storePathName,
                DisplayName = safeName,
                ByteCount = (int)byteCount,
                MimeType = MimeTypeOf(extension),
                QuoteType = quoteType,
                QuoteTargetId = quoteTargetId
            };
            try
            {
                groupMessageExtraRepo.Add(extra);
            }
            catch
            {
                storage.Delete(storePathName, out _);
                throw;
            }
            var members = Members(groupId, group.OwnerUserId);
            var mentionedIds = ParseMentionIds(message.MentionedUserIds);
            result = BuildMessageItem(message, currentUserId, members, extra, []);
            notificationService.GroupChat(groupId, messageId, members.Select(x => x.Id), mentionedIds);
            if (mentionedIds.Count > 0)
                notificationService.GroupMention(groupId, messageId, mentionedIds);
            return true;
        }

        public bool TryReadAttachment(int groupMessageId,
            out GroupChatAttachmentReadResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            var message = groupMessageRepo.GetById(groupMessageId);
            if (message is null || !IsFormalMember(message.GroupId, currentUserId))
            {
                errmsg = "找不到该附件，或无权下载";
                return false;
            }
            var extra = groupMessageExtraRepo.GetByMessageId(groupMessageId);
            if (extra is null || extra.AttachmentType == ChatAttachmentType.None
                || string.IsNullOrWhiteSpace(extra.StorePathName))
            {
                errmsg = "这条消息没有附件";
                return false;
            }
            var stream = storage.Read(extra.StorePathName);
            if (stream is null)
            {
                errmsg = "文件已丢失";
                return false;
            }
            result = new GroupChatAttachmentReadResult(
                stream,
                extra.DisplayName ?? "附件",
                extra.MimeType ?? "application/octet-stream");
            return true;
        }

        public bool TryToggleReaction(int messageId, string? emojiKey,
            out List<GroupChatReactionSummary>? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            var message = groupMessageRepo.GetById(messageId);
            if (message is null)
            {
                errmsg = "消息不存在";
                return false;
            }
            if (!IsFormalMember(message.GroupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能回应";
                return false;
            }
            var emoji = (emojiKey ?? "").Trim();
            if (emoji.Length == 0)
            {
                errmsg = "表情不能为空";
                return false;
            }
            var existing = groupMessageReactionRepo.FindMineAny(messageId, emoji, currentUserId);
            if (existing is null)
                groupMessageReactionRepo.AddReaction(new GroupMessageReaction { GroupMessageId = messageId, EmojiKey = emoji });
            else if (existing.Deleted)
                groupMessageReactionRepo.RestoreReaction(existing);
            else
                groupMessageReactionRepo.RemoveReaction(existing);
            result = BuildReactionSummaries(messageId,
                groupMessageReactionRepo.OfMessage(messageId).ToList(), currentUserId);
            return true;
        }

        public List<GroupChatReactorItem> GetReactors(int messageId, string? emojiKey)
        {
            var emoji = (emojiKey ?? "").Trim();
            var reactors = groupMessageReactionRepo.OfMessage(messageId)
                .Where(x => x.EmojiKey == emoji).ToList();
            var userIds = reactors.Select(x => x.CreatorUserId).Distinct().ToList();
            if (userIds.Count == 0)
                return [];
            var users = userRepo.All.Where(x => userIds.Contains(x.Id)).ToList();
            var avatarMatIds = users.Select(x => x.AvatarMaterialId).Where(x => x > 0).Distinct().ToList();
            var avatarPaths = materialRepo.Existing
                .Where(x => avatarMatIds.Contains(x.Id))
                .Select(x => new { x.Id, x.StorePathName }).ToList();
            return userIds
                .Select(id =>
                {
                    var u = users.FirstOrDefault(x => x.Id == id);
                    var name = u is null ? $"用户{id}"
                        : (u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? $"用户{id}"));
                    var avatar = u is null ? User.defaultAvatar
                        : (AvatarUrl(avatarPaths.FirstOrDefault(x => x.Id == u.AvatarMaterialId)?.StorePathName) ?? User.defaultAvatar);
                    return new GroupChatReactorItem(id, name, avatar);
                })
                .OrderBy(x => x.Name)
                .ToList();
        }

        /// <summary>进入群聊会话页面后上报心跳，登记当前在线（按群区分，不与私聊在线混用）</summary>
        public bool TryReportPresence(int groupId, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能查看";
                return false;
            }
            groupPresenceTracker.Touch(groupId, currentUserId);
            return true;
        }

        /// <summary>返回当前打开了该群聊会话页面的成员名单与人数</summary>
        public GroupChatOnlineResult? GetOnlineMembers(int groupId, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
            {
                errmsg = "请先登录";
                return null;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能查看";
                return null;
            }
            var onlineIds = groupPresenceTracker.OnlineUserIds(groupId);
            var users = userRepo.All
                .Where(x => onlineIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted, x.AvatarMaterialId }).ToList();
            var avatarMatIds = users.Select(x => x.AvatarMaterialId).Where(x => x > 0).Distinct().ToList();
            var avatarPaths = materialRepo.Existing
                .Where(x => avatarMatIds.Contains(x.Id))
                .Select(x => new { x.Id, x.StorePathName }).ToList();
            var members = onlineIds.Select(id =>
            {
                var u = users.FirstOrDefault(x => x.Id == id);
                var name = u is null ? $"用户{id}"
                    : (u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? $"用户{id}"));
                var avatar = u is null ? User.defaultAvatar
                    : (AvatarUrl(avatarPaths.FirstOrDefault(x => x.Id == u.AvatarMaterialId)?.StorePathName) ?? User.defaultAvatar);
                return new GroupChatOnlineMemberItem(id, name, avatar);
            }).OrderBy(x => x.Name).ToList();
            return new GroupChatOnlineResult(members.Count, members);
        }

        private UserGroup? ValidateGroupAndMember(int groupId, int currentUserId, out string? errmsg)
        {
            errmsg = null;
            if (groupId < 0)
            {
                errmsg = "请选择用户组";
                return null;
            }
            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "用户组不存在";
                return null;
            }
            if (!IsFormalMember(groupId, currentUserId))
            {
                errmsg = "只有组内正式成员才能发送组内群发";
                return null;
            }
            return group;
        }

        private bool IsFormalMember(int groupId, int userId)
        {
            var relation = userToGroupRepo.GetRelation(groupId, userId);
            return relation is not null && relation.Type.IsFormalMember();
        }

        private string? MentionIds(string content, int groupId, int ownerId, int senderId)
        {
            if (string.IsNullOrWhiteSpace(content))
                return null;
            var mentioned = FindMentions(content, Members(groupId, ownerId), senderId);
            return mentioned.Count == 0 ? null : string.Join(",", mentioned);
        }

        private string? AvatarUrl(string? storePathName)
        {
            return string.IsNullOrEmpty(storePathName) ? null : storage.FullUrl(storePathName);
        }

        /// <summary>
        /// 默认用户组没有设置组头像时，使用站内 hw.png
        /// </summary>
        private static string? DefaultAvatarOf(int groupId)
            => groupId == UserGroup.DefaultGroupId ? UserGroup.DefaultGroupAvatar : null;

        private List<GroupChatMemberItem> Members(int groupId, int ownerId)
        {
            var memberIds = userToGroupRepo.GetMembers(groupId);
            if (!memberIds.Contains(ownerId))
                memberIds.Add(ownerId);
            var users = userRepo.All
                .Where(x => memberIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted, x.AvatarMaterialId, x.Type })
                .ToList();
            var avatarMatIds = users.Select(x => x.AvatarMaterialId)
                .Where(x => x > 0).Distinct().ToList();
            var avatarPaths = materialRepo.Existing
                .Where(x => avatarMatIds.Contains(x.Id))
                .Select(x => new { x.Id, x.StorePathName }).ToList();
            return memberIds
                .Select(id =>
                {
                    var user = users.FirstOrDefault(x => x.Id == id);
                    var name = user is null
                        ? $"用户{id}"
                        : (user.Deleted ? $"{user.Name}（已注销）" : (user.Name ?? $"用户{id}"));
                    var avatar = user is null
                        ? User.defaultAvatar
                        : (AvatarUrl(avatarPaths.FirstOrDefault(x => x.Id == user.AvatarMaterialId)?.StorePathName) ?? User.defaultAvatar);
                    return new GroupChatMemberItem(id, name, avatar, user?.Type ?? UserType.Tourist, id == ownerId);
                })
                .OrderByDescending(x => x.IsOwner)
                .ThenBy(x => x.Name)
                .ToList();
        }

        private GroupChatMessageItem BuildMessageItem(GroupMessage message, int currentUserId,
            List<GroupChatMemberItem> members, GroupMessageExtra? extra, List<GroupMessageReaction> reactions)
        {
            var sender = members.FirstOrDefault(x => x.Id == message.CreatorUserId);
            var senderName = sender?.Name ?? SenderFallbackName(message.CreatorUserId);
            var mentionedIds = ParseMentionIds(message.MentionedUserIds);
            var mentions = mentionedIds
                .Select(id =>
                {
                    var member = members.FirstOrDefault(x => x.Id == id);
                    return new GroupChatMentionItem(id,
                        member?.Name ?? SenderFallbackName(id));
                })
                .ToList();
            GroupChatAttachmentView? attachment = null;
            if (extra is not null && extra.AttachmentType != ChatAttachmentType.None)
            {
                attachment = new GroupChatAttachmentView(
                    extra.AttachmentType,
                    extra.DisplayName ?? "附件",
                    extra.ByteCount,
                    extra.MimeType ?? "application/octet-stream");
            }
            var quote = extra is not null && extra.QuoteType != ChatQuoteType.None
                ? BuildQuoteView(extra.QuoteType, extra.QuoteTargetId, message.GroupId, currentUserId)
                : null;
            return new GroupChatMessageItem(
                message.Id,
                message.CreatorUserId,
                senderName,
                sender?.Avatar ?? User.defaultAvatar,
                sender?.Type ?? UserType.Tourist,
                message.Content ?? "",
                message.Created.ToString("yyyy-MM-dd HH:mm:ss"),
                mentions,
                message.CreatorUserId == currentUserId,
                attachment,
                quote,
                BuildReactionSummaries(message.Id, reactions, currentUserId))
            {
                ForwardFrom = message.ForwardFrom
            };
        }

        private List<GroupChatReactionSummary> BuildReactionSummaries(int messageId,
            List<GroupMessageReaction> reactions, int currentUserId)
        {
            return reactions
                .GroupBy(r => r.EmojiKey)
                .Select(g => new GroupChatReactionSummary(
                    g.Key, g.Count(), g.Any(x => x.CreatorUserId == currentUserId)))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.EmojiKey)
                .ToList();
        }

        private GroupChatQuoteView BuildQuoteView(ChatQuoteType type, int targetId,
            int groupId, int currentUserId)
        {
            string typeText = type switch
            {
                ChatQuoteType.File => "文件",
                ChatQuoteType.Material => "素材",
                ChatQuoteType.Wiki => "词条",
                ChatQuoteType.GroupMessage => "群发消息",
                _ => "引用"
            };

            if (type == ChatQuoteType.File)
            {
                FileItem? file = fileItemRepo.GetById(targetId);
                if (file is null)
                    return GroupChatQuoteView.Deleted(type, typeText, targetId);
                return new GroupChatQuoteView(type, typeText, targetId, file.DisplayName ?? "未命名文件")
                {
                    Subtitle = FormatSize(file.ByteCount),
                    Url = $"/viewFileItem/{file.Id}"
                };
            }
            if (type == ChatQuoteType.Material)
            {
                Material? material = materialRepo.GetById(targetId);
                if (material is null)
                    return GroupChatQuoteView.Deleted(type, typeText, targetId);
                string? src = string.IsNullOrEmpty(material.StorePathName)
                    ? null : storage.FullUrl(material.StorePathName);
                return new GroupChatQuoteView(type, typeText, targetId, material.Name ?? "未命名素材")
                {
                    Subtitle = material.Desc,
                    Src = src
                };
            }
            if (type == ChatQuoteType.Wiki)
            {
                WikiItem? wiki = wikiItemRepo.GetById(targetId);
                if (wiki is null)
                    return GroupChatQuoteView.Deleted(type, typeText, targetId);
                string? pathName = wiki.UrlPathName;
                return new GroupChatQuoteView(type, typeText, targetId, wiki.Title ?? "未命名词条")
                {
                    Subtitle = pathName is null ? null : $"/w/{pathName}",
                    Url = pathName is null ? null : $"/w/{pathName}"
                };
            }
            if (type == ChatQuoteType.GroupMessage)
            {
                GroupMessage? target = groupMessageRepo.GetById(targetId);
                if (target is null || target.GroupId != groupId)
                    return GroupChatQuoteView.Deleted(type, typeText, targetId);
                var targetExtra = groupMessageExtraRepo.GetByMessageId(targetId);
                return new GroupChatQuoteView(
                    type,
                    typeText,
                    targetId,
                    target.CreatorUserId == currentUserId ? "我" : SenderFallbackName(target.CreatorUserId))
                {
                    Subtitle = target.Created.ToString("yyyy-MM-dd HH:mm"),
                    Preview = Preview(target.Content, targetExtra)
                };
            }
            return GroupChatQuoteView.Deleted(type, typeText, targetId);
        }

        private bool ValidateQuote(ChatQuoteType quoteType, int quoteTargetId,
            int groupId, out string? errmsg)
        {
            errmsg = null;
            if (quoteType == ChatQuoteType.None)
            {
                if (quoteTargetId != 0)
                {
                    errmsg = "引用参数不正确";
                    return false;
                }
                return true;
            }
            if (quoteTargetId <= 0)
            {
                errmsg = "请选择要引用的内容";
                return false;
            }
            if (quoteType == ChatQuoteType.File)
            {
                if (fileItemRepo.GetById(quoteTargetId) is null)
                {
                    errmsg = "找不到要引用的文件";
                    return false;
                }
                return true;
            }
            if (quoteType == ChatQuoteType.Material)
            {
                if (materialRepo.GetById(quoteTargetId) is null)
                {
                    errmsg = "找不到要引用的素材";
                    return false;
                }
                return true;
            }
            if (quoteType == ChatQuoteType.Wiki)
            {
                if (wikiItemRepo.GetById(quoteTargetId) is null)
                {
                    errmsg = "找不到要引用的词条";
                    return false;
                }
                return true;
            }
            if (quoteType == ChatQuoteType.GroupMessage)
            {
                var target = groupMessageRepo.GetById(quoteTargetId);
                if (target is null || target.GroupId != groupId)
                {
                    errmsg = "只能引用当前用户组内的群发消息";
                    return false;
                }
                return true;
            }
            errmsg = "不支持的引用类型";
            return false;
        }

        private string SenderFallbackName(int userId)
        {
            var user = userRepo.All.FirstOrDefault(x => x.Id == userId);
            if (user is null)
                return $"用户{userId}";
            return user.Deleted ? $"{user.Name}（已注销）" : (user.Name ?? $"用户{userId}");
        }

        private static List<int> ParseMentionIds(string? stored)
        {
            if (string.IsNullOrWhiteSpace(stored))
                return [];
            return stored.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x, out var id) ? id : 0)
                .Where(x => x > 0)
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// 从正文识别 @成员，只认可当前组正式成员的完整用户名
        /// </summary>
        private static List<int> FindMentions(string content,
            List<GroupChatMemberItem> members, int senderId)
        {
            var result = new List<int>();
            foreach (var member in members
                .Where(x => x.Id != senderId)
                .OrderByDescending(x => x.Name.Length))
            {
                if (result.Count >= MaxMentions)
                    break;
                if (string.IsNullOrWhiteSpace(member.Name))
                    continue;
                var pattern = $@"@{Regex.Escape(member.Name)}(?![A-Za-z0-9_\u4E00-\u9FA5])";
                if (Regex.IsMatch(content, pattern))
                    result.Add(member.Id);
            }
            return result;
        }

        private static string Preview(string? content, GroupMessageExtra? extra)
        {
            var oneLine = (content ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (oneLine.Length > 0)
                return oneLine.Length > 40 ? oneLine[..40] + "..." : oneLine;
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.Voice)
                return "[语音]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "";
        }

        private static string SafeFileName(string? displayName)
        {
            string name = Path.GetFileName((displayName ?? "").Trim());
            if (string.IsNullOrWhiteSpace(name))
                return "附件";
            const int maxNameLength = ChatMessageExtra.displayNameMaxLength;
            if (name.Length <= maxNameLength)
                return name;
            string extension = Path.GetExtension(name);
            int keep = Math.Max(1, maxNameLength - extension.Length);
            return name[..keep] + extension;
        }

        private static string MimeTypeOf(string extension)
        {
            return mimeTypes.TryGetValue(extension, out string? mime)
                ? mime
                : "application/octet-stream";
        }

        private static string FormatSize(int bytes)
        {
            if (bytes < 1024)
                return $"{bytes} B";
            if (bytes < 1024 * 1024)
                return $"{bytes / 1024.0:0.#} KB";
            return $"{bytes / 1024.0 / 1024.0:0.#} MB";
        }
    }

    public class GroupChatGroupItem(
        int groupId, string name, string? avatar, int memberCount, string lastMessage, string lastTime,
        int unreadCount, int mentionCount, bool pinned, bool muted,
        string lastSenderName = "", bool lastFromMe = false)
    {
        public int GroupId { get; set; } = groupId;
        public string Name { get; set; } = name;
        public string? Avatar { get; set; } = avatar;
        public int MemberCount { get; set; } = memberCount;
        public string LastMessage { get; set; } = lastMessage;
        public string LastTime { get; set; } = lastTime;
        public int UnreadCount { get; set; } = unreadCount;
        public int MentionCount { get; set; } = mentionCount;
        public bool Pinned { get; set; } = pinned;
        /// <summary>是否对当前用户免打扰</summary>
        public bool Muted { get; set; } = muted;
        /// <summary>最后一条消息的发送者名字，没有消息时为空</summary>
        public string LastSenderName { get; set; } = lastSenderName;
        /// <summary>最后一条消息是否由当前用户发出</summary>
        public bool LastFromMe { get; set; } = lastFromMe;
    }

    public class GroupChatHistoryResult(
        int groupId, string groupName, string? groupAvatar, int ownerId,
        List<GroupChatMemberItem> members, List<GroupChatMessageItem> items, bool hasMore)
    {
        public int GroupId { get; set; } = groupId;
        public string GroupName { get; set; } = groupName;
        public string? GroupAvatar { get; set; } = groupAvatar;
        public int OwnerId { get; set; } = ownerId;
        public List<GroupChatMemberItem> Members { get; set; } = members;
        public List<GroupChatMessageItem> Items { get; set; } = items;
        public bool HasMore { get; set; } = hasMore;
        public int UnreadCount { get; set; }
        public int UnreadImageCount { get; set; }
        public int UnreadFileCount { get; set; }
        public int UnreadMentionCount { get; set; }
        public int FirstUnreadMessageId { get; set; }
    }

    public class GroupChatMemberItem(int id, string name, string avatar, UserType type, bool isOwner)
    {
        public int Id { get; set; } = id;
        public string Name { get; set; } = name;
        public string Avatar { get; set; } = avatar;
        public UserType Type { get; set; } = type;
        public bool IsOwner { get; set; } = isOwner;
    }

    public class GroupChatMessageItem(
        int id, int senderId, string senderName, string senderAvatar, UserType senderType,
        string content, string time, List<GroupChatMentionItem> mentions, bool fromMe,
        GroupChatAttachmentView? attachment, GroupChatQuoteView? quote,
        List<GroupChatReactionSummary>? reactions = null)
    {
        public int Id { get; set; } = id;
        public int SenderId { get; set; } = senderId;
        public string SenderName { get; set; } = senderName;
        public string SenderAvatar { get; set; } = senderAvatar;
        public UserType SenderType { get; set; } = senderType;
        public string Content { get; set; } = content;
        public string Time { get; set; } = time;
        public List<GroupChatMentionItem> Mentions { get; set; } = mentions;
        public bool FromMe { get; set; } = fromMe;
        public GroupChatAttachmentView? Attachment { get; set; } = attachment;
        public GroupChatQuoteView? Quote { get; set; } = quote;
        public string? ForwardFrom { get; set; }
        public List<GroupChatReactionSummary> Reactions { get; set; } = reactions ?? [];
    }

    public class GroupChatReactionSummary(string emojiKey, int count, bool reactedByMe)
    {
        public string EmojiKey { get; set; } = emojiKey;
        public int Count { get; set; } = count;
        public bool ReactedByMe { get; set; } = reactedByMe;
    }

    public class GroupChatReactorItem(int userId, string name, string avatar)
    {
        public int UserId { get; set; } = userId;
        public string Name { get; set; } = name;
        public string Avatar { get; set; } = avatar;
    }

    public class GroupChatOnlineMemberItem(int userId, string name, string avatar)
    {
        public int UserId { get; set; } = userId;
        public string Name { get; set; } = name;
        public string Avatar { get; set; } = avatar;
    }

    public class GroupChatOnlineResult(int count, List<GroupChatOnlineMemberItem> members)
    {
        public int Count { get; set; } = count;
        public List<GroupChatOnlineMemberItem> Members { get; set; } = members;
    }

    public class GroupChatMentionItem(int userId, string name)
    {
        public int UserId { get; set; } = userId;
        public string Name { get; set; } = name;
    }

    public class GroupChatAttachmentView(
        ChatAttachmentType type, string displayName, int byteCount, string mimeType)
    {
        public ChatAttachmentType Type { get; set; } = type;
        public string DisplayName { get; set; } = displayName;
        public int ByteCount { get; set; } = byteCount;
        public string MimeType { get; set; } = mimeType;
    }

    public class GroupChatQuoteView(
        ChatQuoteType type, string typeText, int targetId, string title)
    {
        public ChatQuoteType Type { get; set; } = type;
        public string TypeText { get; set; } = typeText;
        public int TargetId { get; set; } = targetId;
        public string Title { get; set; } = title;
        public string? Subtitle { get; set; }
        public string? Url { get; set; }
        public string? Src { get; set; }
        public string? Preview { get; set; }
        public bool Available { get; set; } = true;

        public static GroupChatQuoteView Deleted(ChatQuoteType type, string typeText, int targetId)
        {
            return new GroupChatQuoteView(type, typeText, targetId, "引用内容已删除")
            {
                Available = false
            };
        }
    }

    public class GroupChatAttachmentReadResult(Stream stream, string downloadName, string mimeType)
    {
        public Stream Stream { get; set; } = stream;
        public string DownloadName { get; set; } = downloadName;
        public string MimeType { get; set; } = mimeType;
    }
}
