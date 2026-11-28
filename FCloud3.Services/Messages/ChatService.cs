using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using System.Text.Json.Serialization;

namespace FCloud3.Services.Messages
{
    public class ChatService(
        ChatMessageRepo messageRepo,
        UserRepo userRepo,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public const int MaxContentLength = 512;
        public const int PageSize = 40;

        public List<ChatConversationItem> Conversations()
        {
            int currentUserId = operatingUserIdProvider.Get();
            if (currentUserId <= 0)
                return [];

            // 私聊数据量通常不大；按最新消息倒序取足够覆盖会话列表的范围
            var recentMessages = messageRepo.Mine
                .OrderByDescending(x => x.Id)
                .Take(5000)
                .Select(x => new
                {
                    x.Id,
                    x.CreatorUserId,
                    x.ReceiverId,
                    x.Content,
                    x.Read,
                    x.Created
                })
                .ToList();

            var conversations = recentMessages
                .GroupBy(x => x.CreatorUserId == currentUserId ? x.ReceiverId : x.CreatorUserId)
                .Where(x => x.Key > 0)
                .Select(x =>
                {
                    var last = x.First();
                    int unread = x.Count(m => m.CreatorUserId == x.Key
                        && m.ReceiverId == currentUserId
                        && !m.Read);
                    return new ChatConversationItem(
                        x.Key,
                        "",
                        Preview(last.Content),
                        last.Created,
                        unread);
                })
                .OrderByDescending(x => x.LastTimeValue)
                .Take(100)
                .ToList();

            var peerIds = conversations.Select(x => x.UserId).Distinct().ToList();
            var users = userRepo.All
                .Where(x => peerIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted })
                .ToList();

            foreach (var conversation in conversations)
            {
                var user = users.FirstOrDefault(x => x.Id == conversation.UserId);
                if (user is null)
                {
                    conversation.UserName = $"用户{conversation.UserId}";
                    continue;
                }
                conversation.UserName = user.Deleted
                    ? $"{user.Name}（已注销）"
                    : (user.Name ?? $"用户{conversation.UserId}");
            }
            return conversations;
        }

        public bool TryGetHistory(int peerUserId, int beforeId, int afterId, out ChatHistoryResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (peerUserId <= 0)
            {
                errmsg = "请选择聊天对象";
                return false;
            }
            if (peerUserId == currentUserId)
            {
                errmsg = "不能和自己私聊";
                return false;
            }
            var peer = userRepo.GetById(peerUserId);
            if (peer is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return false;
            }

            var query = messageRepo.Between(currentUserId, peerUserId).Where(x => !x.Deleted);
            bool hasMore;
            List<Message> messages;
            if (afterId > 0)
            {
                messages = query
                    .Where(x => x.Id > afterId)
                    .OrderBy(x => x.Id)
                    .Take(PageSize)
                    .ToList();
                hasMore = messages.Count >= PageSize;
            }
            else
            {
                if (beforeId > 0)
                    query = query.Where(x => x.Id < beforeId);
                messages = query
                    .OrderByDescending(x => x.Id)
                    .Take(PageSize)
                    .ToList();
                messages.Reverse();
                hasMore = query.Count() > messages.Count;
            }

            var items = messages.Select(x => new ChatMessageItem(
                x.Id,
                x.CreatorUserId == currentUserId,
                x.Content ?? "",
                x.Created,
                x.Read)).ToList();

            result = new ChatHistoryResult(peerUserId, peer.Name ?? $"用户{peerUserId}", items, hasMore);
            return true;
        }

        public bool TrySend(int receiverId, string? content, out ChatMessageItem? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (receiverId <= 0)
            {
                errmsg = "请选择聊天对象";
                return false;
            }
            if (receiverId == currentUserId)
            {
                errmsg = "不能和自己私聊";
                return false;
            }
            var receiver = userRepo.GetById(receiverId);
            if (receiver is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return false;
            }

            string text = content?.Trim() ?? "";
            if (text.Length == 0)
            {
                errmsg = "不能发送空消息";
                return false;
            }
            if (text.Length > MaxContentLength)
            {
                errmsg = $"单条消息不能超过{MaxContentLength}个字";
                return false;
            }

            var message = new Message
            {
                ReceiverId = receiverId,
                Content = text,
                ContentType = MessageContentType.Text,
                Read = false
            };
            int id = messageRepo.Add(message);
            result = new ChatMessageItem(id, true, text, message.Created, false);
            return true;
        }

        public bool TryMarkRead(int peerUserId, out string? errmsg)
        {
            errmsg = null;
            if (peerUserId <= 0)
            {
                errmsg = "请选择聊天对象";
                return false;
            }
            if (peerUserId == operatingUserIdProvider.Get())
            {
                errmsg = "不能和自己私聊";
                return false;
            }
            messageRepo.MarkConversationRead(peerUserId);
            return true;
        }

        public int UnreadCount()
            => messageRepo.UnreadForCurrentUser.Count();

        private static string Preview(string? content)
        {
            string text = (content ?? "")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();
            return text.Length > 60 ? text[..60] + "..." : text;
        }

        public class ChatConversationItem(
            int userId,
            string userName,
            string lastContent,
            DateTime lastTimeValue,
            int unreadCount)
        {
            public int UserId { get; set; } = userId;
            public string UserName { get; set; } = userName;
            public string LastContent { get; set; } = lastContent;
            public string LastTime { get; set; } = lastTimeValue.ToString("yyyy-MM-dd HH:mm");
            public int UnreadCount { get; set; } = unreadCount;
            [JsonIgnore]
            public DateTime LastTimeValue { get; set; } = lastTimeValue;
        }

        public class ChatHistoryResult(
            int userId,
            string userName,
            List<ChatMessageItem> items,
            bool hasMore)
        {
            public int UserId { get; set; } = userId;
            public string UserName { get; set; } = userName;
            public List<ChatMessageItem> Items { get; set; } = items;
            public bool HasMore { get; set; } = hasMore;
        }

        public class ChatMessageItem(
            int id,
            bool fromMe,
            string content,
            DateTime timeValue,
            bool read)
        {
            public int Id { get; set; } = id;
            public bool FromMe { get; set; } = fromMe;
            public string Content { get; set; } = content;
            public string Time { get; set; } = timeValue.ToString("yyyy-MM-dd HH:mm");
            public bool Read { get; set; } = read;
        }
    }
}
