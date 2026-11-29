using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;

namespace FCloud3.Services.Messages
{
    /// <summary>
    /// 站长只读查看私聊/群聊记录。不提供发送、修改或删除能力。
    /// </summary>
    public class AdminChatLogService(
        ChatMessageRepo chatMessageRepo,
        ChatMessageExtraRepo chatMessageExtraRepo,
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        UserRepo userRepo,
        UserGroupRepo userGroupRepo)
    {
        public const int PageSize = 100;

        public AdminChatLogResult? QueryPrivate(string? user1, string? user2,
            string? date, int skip, out string? errmsg)
        {
            errmsg = null;
            var first = ResolveUser(user1, out errmsg);
            if (first is null)
                return null;
            var second = ResolveUser(user2, out errmsg);
            if (second is null)
                return null;
            if (first.Id == second.Id)
            {
                errmsg = "用户1和用户2不能是同一个人";
                return null;
            }
            var range = ParseDateRange(date, out errmsg);
            if (range is null)
                return null;

            var query = chatMessageRepo.Existing.Where(x =>
                (x.CreatorUserId == first.Id && x.ReceiverId == second.Id)
                || (x.CreatorUserId == second.Id && x.ReceiverId == first.Id));
            if (range.Start is DateTime start && range.End is DateTime end)
                query = query.Where(x => x.Created >= start && x.Created < end);

            return BuildPrivateResult(query, first, second, skip);
        }

        public AdminChatLogResult? QueryGroup(string? group, string? date, int skip, out string? errmsg)
        {
            errmsg = null;
            var target = ResolveGroup(group, out errmsg);
            if (target is null)
                return null;
            var range = ParseDateRange(date, out errmsg);
            if (range is null)
                return null;

            var query = groupMessageRepo.Existing.Where(x => x.GroupId == target.Id);
            if (range.Start is DateTime start && range.End is DateTime end)
                query = query.Where(x => x.Created >= start && x.Created < end);

            return BuildGroupResult(query, target, skip);
        }

        private AdminChatLogResult BuildPrivateResult(IQueryable<Message> query,
            User first, User second, int skip)
        {
            skip = Math.Max(0, skip);
            int total = query.Count();
            var messages = query.OrderBy(x => x.Created).ThenBy(x => x.Id)
                .Skip(skip).Take(PageSize).ToList();
            var extras = chatMessageExtraRepo.GetByMessageIds(messages.Select(x => x.Id));
            var userIds = messages.Select(x => x.CreatorUserId)
                .Concat(messages.Select(x => x.ReceiverId))
                .Distinct().ToList();
            var users = userRepo.All.Where(x => userIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted }).ToList();

            var items = messages.Select(x =>
            {
                var extra = extras.GetValueOrDefault(x.Id);
                var sender = users.FirstOrDefault(u => u.Id == x.CreatorUserId);
                var receiver = users.FirstOrDefault(u => u.Id == x.ReceiverId);
                return new AdminChatLogItem
                {
                    Id = x.Id,
                    SenderId = x.CreatorUserId,
                    SenderName = DisplayUserName(sender?.Name, sender?.Deleted, x.CreatorUserId),
                    TargetId = x.ReceiverId,
                    TargetName = DisplayUserName(receiver?.Name, receiver?.Deleted, x.ReceiverId),
                    Content = x.Content ?? "",
                    Time = x.Created.ToString("yyyy-MM-dd HH:mm:ss"),
                    Read = x.Read,
                    Attachment = BuildAttachment(extra?.AttachmentType, extra?.DisplayName,
                        extra?.ByteCount, extra?.MimeType),
                    Quote = BuildQuote(extra?.QuoteType, extra?.QuoteTargetId),
                    Mentions = []
                };
            }).ToList();

            return new AdminChatLogResult
            {
                Mode = "private",
                Title = $"{first.Name}（ID:{first.Id}） ↔ {second.Name}（ID:{second.Id}）",
                TotalCount = total,
                HasMore = skip + items.Count < total,
                Items = items
            };
        }

        private AdminChatLogResult BuildGroupResult(IQueryable<GroupMessage> query,
            UserGroup group, int skip)
        {
            skip = Math.Max(0, skip);
            int total = query.Count();
            var messages = query.OrderBy(x => x.Created).ThenBy(x => x.Id)
                .Skip(skip).Take(PageSize).ToList();
            var extras = groupMessageExtraRepo.GetByMessageIds(messages.Select(x => x.Id));
            var senderIds = messages.Select(x => x.CreatorUserId).Distinct().ToList();
            var users = userRepo.All.Where(x => senderIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted }).ToList();

            var items = messages.Select(x =>
            {
                var extra = extras.GetValueOrDefault(x.Id);
                var sender = users.FirstOrDefault(u => u.Id == x.CreatorUserId);
                var mentionIds = ParseIds(x.MentionedUserIds);
                var mentions = mentionIds.Select(id =>
                {
                    var user = users.FirstOrDefault(u => u.Id == id);
                    return DisplayUserName(user?.Name, user?.Deleted, id);
                }).ToList();
                return new AdminChatLogItem
                {
                    Id = x.Id,
                    SenderId = x.CreatorUserId,
                    SenderName = DisplayUserName(sender?.Name, sender?.Deleted, x.CreatorUserId),
                    TargetId = group.Id,
                    TargetName = group.Name ?? $"用户组{group.Id}",
                    Content = x.Content ?? "",
                    Time = x.Created.ToString("yyyy-MM-dd HH:mm:ss"),
                    Read = null,
                    Attachment = BuildAttachment(extra?.AttachmentType, extra?.DisplayName,
                        extra?.ByteCount, extra?.MimeType),
                    Quote = BuildQuote(extra?.QuoteType, extra?.QuoteTargetId),
                    Mentions = mentions
                };
            }).ToList();

            return new AdminChatLogResult
            {
                Mode = "group",
                Title = $"{group.Name}（ID:{group.Id}）",
                TotalCount = total,
                HasMore = skip + items.Count < total,
                Items = items
            };
        }

        private User? ResolveUser(string? input, out string? errmsg)
        {
            errmsg = null;
            var text = input?.Trim() ?? "";
            if (text.Length == 0)
            {
                errmsg = "请填写用户ID或用户名";
                return null;
            }
            if (int.TryParse(text, out int id) && id > 0)
            {
                var byId = userRepo.GetById(id);
                if (byId is not null)
                {
                    errmsg = null;
                    return byId;
                }
            }
            var matches = userRepo.Existing.Where(x => x.Name != null && x.Name == text)
                .Take(2).ToList();
            if (matches.Count == 0)
            {
                var lower = text.ToLower();
                matches = userRepo.Existing
                    .Where(x => x.Name != null && x.Name.ToLower() == lower)
                    .Take(2).ToList();
            }
            if (matches.Count == 0)
            {
                errmsg = $"找不到用户“{text}”";
                return null;
            }
            if (matches.Count > 1)
            {
                errmsg = $"存在多个名为“{text}”的用户，请改用用户ID";
                return null;
            }
            return matches[0];
        }

        private UserGroup? ResolveGroup(string? input, out string? errmsg)
        {
            errmsg = null;
            var text = input?.Trim() ?? "";
            if (text.Length == 0)
            {
                errmsg = "请填写用户组ID或用户组名";
                return null;
            }
            if (int.TryParse(text, out int id) && id > 0)
            {
                var byId = userGroupRepo.GetById(id);
                if (byId is not null)
                {
                    errmsg = null;
                    return byId;
                }
            }
            var matches = userGroupRepo.Existing.Where(x => x.Name != null && x.Name == text)
                .Take(2).ToList();
            if (matches.Count == 0)
            {
                var lower = text.ToLower();
                matches = userGroupRepo.Existing
                    .Where(x => x.Name != null && x.Name.ToLower() == lower)
                    .Take(2).ToList();
            }
            if (matches.Count == 0)
            {
                errmsg = $"找不到用户组“{text}”";
                return null;
            }
            if (matches.Count > 1)
            {
                errmsg = $"存在多个名为“{text}”的用户组，请改用用户组ID";
                return null;
            }
            return matches[0];
        }

        private static DateRange? ParseDateRange(string? date, out string? errmsg)
        {
            errmsg = null;
            var text = date?.Trim() ?? "";
            if (text.Length == 0)
                return new DateRange(null, null);
            if (!DateTime.TryParseExact(text, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var day))
            {
                errmsg = "日期格式应为 yyyy-MM-dd";
                return null;
            }
            var start = day.Date;
            return new DateRange(start, start.AddDays(1));
        }

        private static AdminChatAttachment? BuildAttachment(ChatAttachmentType? type,
            string? name, int? byteCount, string? mimeType)
        {
            if (type is null || type == ChatAttachmentType.None)
                return null;
            return new AdminChatAttachment
            {
                Type = type.Value,
                TypeText = type == ChatAttachmentType.Image ? "图片" : "文件",
                Name = name ?? "",
                ByteCount = byteCount ?? 0,
                MimeType = mimeType ?? ""
            };
        }

        private static AdminChatQuote? BuildQuote(ChatQuoteType? type, int? targetId)
        {
            if (type is null || type == ChatQuoteType.None)
                return null;
            return new AdminChatQuote
            {
                Type = type.Value,
                TypeText = QuoteTypeText(type.Value),
                TargetId = targetId ?? 0
            };
        }

        private static string QuoteTypeText(ChatQuoteType type)
        {
            return type switch
            {
                ChatQuoteType.File => "文件",
                ChatQuoteType.Material => "素材",
                ChatQuoteType.Wiki => "词条",
                ChatQuoteType.ChatMessage => "私聊消息",
                ChatQuoteType.GroupMessage => "群聊消息",
                _ => "引用"
            };
        }

        private static List<int> ParseIds(string? stored)
        {
            if (string.IsNullOrWhiteSpace(stored))
                return [];
            return stored.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x, out var id) ? id : 0)
                .Where(x => x > 0)
                .Distinct()
                .ToList();
        }

        private static string DisplayUserName(string? name, bool? deleted, int id)
        {
            var text = string.IsNullOrWhiteSpace(name) ? $"ID:{id}" : name!;
            return deleted == true ? $"{text}（已注销）" : text;
        }

        private class DateRange(DateTime? start, DateTime? end)
        {
            public DateTime? Start { get; } = start;
            public DateTime? End { get; } = end;
        }
    }

    public class AdminChatLogResult
    {
        public string Mode { get; set; } = "";
        public string Title { get; set; } = "";
        public int TotalCount { get; set; }
        public bool HasMore { get; set; }
        public List<AdminChatLogItem> Items { get; set; } = [];
    }

    public class AdminChatLogItem
    {
        public int Id { get; set; }
        public int SenderId { get; set; }
        public string SenderName { get; set; } = "";
        public int TargetId { get; set; }
        public string TargetName { get; set; } = "";
        public string Content { get; set; } = "";
        public string Time { get; set; } = "";
        public bool? Read { get; set; }
        public AdminChatAttachment? Attachment { get; set; }
        public AdminChatQuote? Quote { get; set; }
        public List<string> Mentions { get; set; } = [];
    }

    public class AdminChatAttachment
    {
        public ChatAttachmentType Type { get; set; }
        public string TypeText { get; set; } = "";
        public string Name { get; set; } = "";
        public int ByteCount { get; set; }
        public string MimeType { get; set; } = "";
    }

    public class AdminChatQuote
    {
        public ChatQuoteType Type { get; set; }
        public string TypeText { get; set; } = "";
        public int TargetId { get; set; }
    }
}
