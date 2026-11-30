using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;

namespace FCloud3.Services.Messages
{
    public class ChatForwardService(
        ChatMessageRepo chatMessageRepo,
        ChatMessageExtraRepo chatMessageExtraRepo,
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        UserRepo userRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        ChatModerationService chatModerationService,
        NotificationService notificationService,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public bool TryForward(ChatForwardSourceKind sourceKind, int sourceMessageId,
            ChatForwardTargetKind targetKind, int targetId,
            out ChatForwardResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            if (!chatModerationService.TryEnsureCanSend(out errmsg))
                return false;
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            if (sourceMessageId <= 0 || targetId <= 0)
            {
                errmsg = "转发的消息或目标不正确";
                return false;
            }

            string content;
            string forwardFrom;
            ChatAttachmentType attachmentType;
            string? storePathName;
            string? displayName = null;
            int byteCount = 0;
            string? mimeType = null;
            int? originalPrivatePeerId = null;
            int? originalGroupId = null;

            if (sourceKind == ChatForwardSourceKind.Private)
            {
                var source = chatMessageRepo.GetById(sourceMessageId);
                if (source is null)
                {
                    errmsg = "原消息不存在或已被删除";
                    return false;
                }
                if (source.CreatorUserId != currentUserId && source.ReceiverId != currentUserId)
                {
                    errmsg = "无权转发这条私聊消息";
                    return false;
                }
                var extra = chatMessageExtraRepo.GetByMessageId(source.Id);
                content = source.Content?.Trim() ?? "";
                attachmentType = extra?.AttachmentType ?? ChatAttachmentType.None;
                storePathName = extra?.StorePathName;
                displayName = extra?.DisplayName;
                byteCount = extra?.ByteCount ?? 0;
                mimeType = extra?.MimeType;
                originalPrivatePeerId = source.CreatorUserId == currentUserId
                    ? source.ReceiverId
                    : source.CreatorUserId;
                var sender = userRepo.CachedItemById(source.CreatorUserId);
                string senderName = sender?.Name ?? $"用户{source.CreatorUserId}";
                forwardFrom = $"私聊 · {senderName}";
            }
            else if (sourceKind == ChatForwardSourceKind.Group)
            {
                var source = groupMessageRepo.GetById(sourceMessageId);
                if (source is null)
                {
                    errmsg = "原消息不存在或已被删除";
                    return false;
                }
                var group = userGroupRepo.GetById(source.GroupId);
                if (group is null || !IsFormalMember(source.GroupId, currentUserId, group.OwnerUserId))
                {
                    errmsg = "无权转发这条群聊消息";
                    return false;
                }
                originalGroupId = source.GroupId;
                var extra = groupMessageExtraRepo.GetByMessageId(source.Id);
                content = source.Content?.Trim() ?? "";
                attachmentType = extra?.AttachmentType ?? ChatAttachmentType.None;
                storePathName = extra?.StorePathName;
                displayName = extra?.DisplayName;
                byteCount = extra?.ByteCount ?? 0;
                mimeType = extra?.MimeType;
                forwardFrom = $"群聊 · {group.Name ?? $"用户组{group.Id}"}";
            }
            else
            {
                errmsg = "不支持的转发来源";
                return false;
            }

            if (content.Length == 0 && attachmentType == ChatAttachmentType.None)
            {
                errmsg = "这条消息没有可转发的正文或附件";
                return false;
            }
            if (attachmentType != ChatAttachmentType.None
                && string.IsNullOrWhiteSpace(storePathName))
            {
                errmsg = "原消息附件不完整，无法转发";
                return false;
            }

            int newMessageId;
            string targetName;
            if (targetKind == ChatForwardTargetKind.Private)
            {
                var target = userRepo.GetById(targetId);
                if (target is null)
                {
                    errmsg = "找不到接收用户，或该账户已注销";
                    return false;
                }
                if (targetId == currentUserId)
                {
                    errmsg = "不能转发给自己";
                    return false;
                }
                if (targetId == originalPrivatePeerId)
                {
                    errmsg = "不能转发到原私聊会话";
                    return false;
                }
                targetName = target.Name ?? $"用户{target.Id}";
                var message = new Message
                {
                    ReceiverId = targetId,
                    Content = content,
                    ContentType = attachmentType switch
                    {
                        ChatAttachmentType.Image => MessageContentType.Image,
                        ChatAttachmentType.File => MessageContentType.File,
                        _ => MessageContentType.Text
                    },
                    ForwardFrom = forwardFrom,
                    Read = false
                };
                newMessageId = chatMessageRepo.Add(message);
                if (attachmentType != ChatAttachmentType.None)
                {
                    chatMessageExtraRepo.Add(new ChatMessageExtra
                    {
                        MessageId = newMessageId,
                        AttachmentType = attachmentType,
                        StorePathName = storePathName,
                        DisplayName = displayName ?? "附件",
                        ByteCount = byteCount,
                        MimeType = mimeType,
                        QuoteType = ChatQuoteType.None,
                        QuoteTargetId = 0
                    });
                }
                notificationService.PrivateChat(targetId, newMessageId);
            }
            else if (targetKind == ChatForwardTargetKind.Group)
            {
                var target = userGroupRepo.GetById(targetId);
                if (target is null)
                {
                    errmsg = "找不到目标用户组";
                    return false;
                }
                if (targetId == originalGroupId)
                {
                    errmsg = "不能转发回原群聊";
                    return false;
                }
                if (!IsFormalMember(targetId, currentUserId, target.OwnerUserId))
                {
                    errmsg = "只有目标用户组的正式成员才能转发到该群";
                    return false;
                }
                targetName = target.Name ?? $"用户组{target.Id}";
                var message = new GroupMessage
                {
                    GroupId = targetId,
                    Content = content,
                    MentionedUserIds = null,
                    ForwardFrom = forwardFrom
                };
                newMessageId = groupMessageRepo.Add(message);
                if (attachmentType != ChatAttachmentType.None)
                {
                    groupMessageExtraRepo.Add(new GroupMessageExtra
                    {
                        GroupMessageId = newMessageId,
                        AttachmentType = attachmentType,
                        StorePathName = storePathName,
                        DisplayName = displayName ?? "附件",
                        ByteCount = byteCount,
                        MimeType = mimeType,
                        QuoteType = ChatQuoteType.None,
                        QuoteTargetId = 0
                    });
                }
                var receivers = GroupMemberIds(targetId, target.OwnerUserId);
                notificationService.GroupChat(targetId, newMessageId, receivers, []);
            }
            else
            {
                errmsg = "不支持的转发目标";
                return false;
            }

            result = new ChatForwardResult(targetKind, targetId, targetName, forwardFrom);
            return true;
        }

        private bool IsFormalMember(int groupId, int userId, int ownerId)
            => userId == ownerId || userToGroupRepo.Existing.Any(x =>
                x.GroupId == groupId && x.UserId == userId && x.Type == UserToGroupType.Member);

        private List<int> GroupMemberIds(int groupId, int ownerId)
        {
            var ids = userToGroupRepo.Existing
                .Where(x => x.GroupId == groupId && x.Type == UserToGroupType.Member)
                .Select(x => x.UserId)
                .ToList();
            if (ownerId > 0 && !ids.Contains(ownerId))
                ids.Add(ownerId);
            return ids;
        }
    }

    public enum ChatForwardSourceKind : byte
    {
        Private = 1,
        Group = 2
    }

    public enum ChatForwardTargetKind : byte
    {
        Private = 1,
        Group = 2
    }

    public class ChatForwardResult(
        ChatForwardTargetKind targetKind, int targetId, string targetName, string forwardFrom)
    {
        public ChatForwardTargetKind TargetKind { get; set; } = targetKind;
        public int TargetId { get; set; } = targetId;
        public string TargetName { get; set; } = targetName;
        public string ForwardFrom { get; set; } = forwardFrom;
    }
}
