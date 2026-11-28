using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Messages
{
    public class GroupChatService(
        GroupMessageRepo groupMessageRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        UserRepo userRepo,
        NotificationService notificationService,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public const int MaxContentLength = 512;
        public const int PageSize = 40;
        public const int MaxMentions = 20;

        public List<GroupChatGroupItem> Groups()
        {
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
                return [];

            var groupIds = userToGroupRepo.Existing
                .Where(x => x.UserId == currentUserId && x.Type == UserToGroupType.Member)
                .Select(x => x.GroupId)
                .Distinct()
                .ToList();
            if (groupIds.Count == 0)
                return [];

            var groups = userGroupRepo.Existing
                .Where(x => groupIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.OwnerUserId })
                .ToList();

            var items = new List<GroupChatGroupItem>();
            foreach (var group in groups)
            {
                var last = groupMessageRepo.LastOfGroup(group.Id);
                items.Add(new GroupChatGroupItem(
                    group.Id,
                    group.Name ?? "",
                    userToGroupRepo.GetMembers(group.Id).Count,
                    Preview(last?.Content),
                    last?.Created.ToString("yyyy-MM-dd HH:mm") ?? ""));
            }
            return items
                .OrderByDescending(x => x.LastTime)
                .ThenBy(x => x.Name)
                .ToList();
        }

        public bool TryGetHistory(int groupId, int beforeId, int afterId,
            out GroupChatHistoryResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId <= 0)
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
            var relation = userToGroupRepo.GetRelation(groupId, currentUserId);
            if (relation is null || !relation.Type.IsFormalMember())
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

            var members = Members(groupId, group.OwnerUserId);
            var items = messages
                .Select(x => BuildMessageItem(x, currentUserId, members))
                .ToList();
            result = new GroupChatHistoryResult(
                group.Id, group.Name ?? "", group.OwnerUserId, members, items, hasMore);
            return true;
        }

        public bool TrySend(int groupId, string? content,
            out GroupChatMessageItem? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (groupId <= 0)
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
            var relation = userToGroupRepo.GetRelation(groupId, currentUserId);
            if (relation is null || !relation.Type.IsFormalMember())
            {
                errmsg = "只有组内正式成员才能发送组内群发";
                return false;
            }
            content = content?.Trim();
            if (string.IsNullOrWhiteSpace(content))
            {
                errmsg = "消息内容不能为空";
                return false;
            }
            if (content.Length > MaxContentLength)
            {
                errmsg = $"消息内容不能超过{MaxContentLength}个字符";
                return false;
            }

            var members = Members(groupId, group.OwnerUserId);
            var mentionedIds = FindMentions(content, members, currentUserId);
            var message = new GroupMessage()
            {
                GroupId = groupId,
                Content = content,
                MentionedUserIds = mentionedIds.Count == 0
                    ? null
                    : string.Join(",", mentionedIds)
            };
            int messageId = groupMessageRepo.Add(message);
            result = BuildMessageItem(message, currentUserId, members);
            if (mentionedIds.Count > 0)
                notificationService.GroupMention(groupId, messageId, mentionedIds);
            return true;
        }

        private List<GroupChatMemberItem> Members(int groupId, int ownerId)
        {
            var memberIds = userToGroupRepo.GetMembers(groupId);
            if (!memberIds.Contains(ownerId))
                memberIds.Add(ownerId);
            var users = userRepo.All
                .Where(x => memberIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted })
                .ToList();
            return memberIds
                .Select(id =>
                {
                    var user = users.FirstOrDefault(x => x.Id == id);
                    var name = user is null
                        ? $"用户{id}"
                        : (user.Deleted ? $"{user.Name}（已注销）" : (user.Name ?? $"用户{id}"));
                    return new GroupChatMemberItem(id, name, id == ownerId);
                })
                .OrderByDescending(x => x.IsOwner)
                .ThenBy(x => x.Name)
                .ToList();
        }

        private GroupChatMessageItem BuildMessageItem(GroupMessage message, int currentUserId,
            List<GroupChatMemberItem> members)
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
            return new GroupChatMessageItem(
                message.Id,
                message.CreatorUserId,
                senderName,
                message.Content ?? "",
                message.Created.ToString("yyyy-MM-dd HH:mm"),
                mentions,
                message.CreatorUserId == currentUserId);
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

        private static string Preview(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return "";
            var oneLine = content.Replace('\r', ' ').Replace('\n', ' ').Trim();
            return oneLine.Length > 40 ? oneLine[..40] + "..." : oneLine;
        }
    }

    public class GroupChatGroupItem(
        int groupId, string name, int memberCount, string lastMessage, string lastTime)
    {
        public int GroupId { get; set; } = groupId;
        public string Name { get; set; } = name;
        public int MemberCount { get; set; } = memberCount;
        public string LastMessage { get; set; } = lastMessage;
        public string LastTime { get; set; } = lastTime;
    }

    public class GroupChatHistoryResult(
        int groupId, string groupName, int ownerId,
        List<GroupChatMemberItem> members, List<GroupChatMessageItem> items, bool hasMore)
    {
        public int GroupId { get; set; } = groupId;
        public string GroupName { get; set; } = groupName;
        public int OwnerId { get; set; } = ownerId;
        public List<GroupChatMemberItem> Members { get; set; } = members;
        public List<GroupChatMessageItem> Items { get; set; } = items;
        public bool HasMore { get; set; } = hasMore;
    }

    public class GroupChatMemberItem(int id, string name, bool isOwner)
    {
        public int Id { get; set; } = id;
        public string Name { get; set; } = name;
        public bool IsOwner { get; set; } = isOwner;
    }

    public class GroupChatMessageItem(
        int id, int senderId, string senderName, string content, string time,
        List<GroupChatMentionItem> mentions, bool fromMe)
    {
        public int Id { get; set; } = id;
        public int SenderId { get; set; } = senderId;
        public string SenderName { get; set; } = senderName;
        public string Content { get; set; } = content;
        public string Time { get; set; } = time;
        public List<GroupChatMentionItem> Mentions { get; set; } = mentions;
        public bool FromMe { get; set; } = fromMe;
    }

    public class GroupChatMentionItem(int userId, string name)
    {
        public int UserId { get; set; } = userId;
        public string Name { get; set; } = name;
    }
}
