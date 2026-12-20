using System.Text.RegularExpressions;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;

namespace FCloud3.Services.Messages
{
    /// <summary>
    /// 把某个用户的未读消息整理成邮件里可读的若干行文本，
    /// 供邮箱提醒后台任务使用（不依赖当前登录用户上下文）。
    /// </summary>
    public class UnreadDigestService(
        NotificationRepo notificationRepo,
        GroupMessageRepo groupMessageRepo,
        ChatMessageRepo chatMessageRepo,
        GroupMessageExtraRepo groupMessageExtraRepo,
        ChatMessageExtraRepo chatMessageExtraRepo,
        UserRepo userRepo,
        UserGroupRepo userGroupRepo)
    {
        public const int PreviewLength = 30;

        public class Digest
        {
            public int Total { get; set; }
            public List<string> Lines { get; set; } = [];
        }

        public Digest Collect(int userId, DateTime since, DateTime until, int maxItems = 20)
        {
            var digest = new Digest();
            if (userId <= 0 || since >= until)
                return digest;

            var notifs = notificationRepo.Existing
                .Where(x => x.Receiver == userId
                    && !x.Read
                    && !x.Silent
                    && x.Created > since
                    && x.Created <= until
                    && (x.Type == NotifType.GroupChat
                        || x.Type == NotifType.GroupMention
                        || x.Type == NotifType.PrivateChat))
                .OrderBy(x => x.Created)
                .Select(x => new { x.Id, x.Type, x.Sender, x.Param1, x.Param2, x.Created })
                .ToList();
            digest.Total = notifs.Count;
            if (notifs.Count == 0)
                return digest;

            foreach (var n in notifs.Take(maxItems))
            {
                string kind;
                string source;
                string preview;
                if (n.Type == NotifType.PrivateChat)
                {
                    kind = "私聊";
                    source = userName(n.Param1) ?? "某位成员";
                    var message = chatMessageRepo.GetById(n.Param2);
                    var extra = message is null ? null : chatMessageExtraRepo.GetByMessageId(n.Param2);
                    preview = Preview(message?.Content, extra);
                }
                else
                {
                    kind = n.Type == NotifType.GroupMention ? "组内群发@你" : "组内群发";
                    source = userGroupRepo.GetById(n.Param1)?.Name ?? $"组 {n.Param1}";
                    var message = groupMessageRepo.GetById(n.Param2);
                    var extra = message is null ? null : groupMessageExtraRepo.GetByMessageId(n.Param2);
                    preview = Preview(message?.Content, extra);
                }
                var sender = userName(n.Sender);
                var who = string.IsNullOrWhiteSpace(sender) ? "" : $"{sender}：";
                digest.Lines.Add($"【{kind}】{source} · {who}{preview}（{n.Created:yyyy-MM-dd HH:mm}）");
            }
            return digest;
        }

        private string? userName(int id)
            => id <= 0 ? null : userRepo.GetNameById(id);

        private static bool IsSticker(string? content)
            => Regex.IsMatch((content ?? "").Trim(), @"^\[表情:[^\]]+\]$");

        private static string Preview(string? content, GroupMessageExtra? extra)
        {
            if (IsSticker(content))
                return "[表情]";
            var text = OneLine(content);
            if (text.Length > 0)
                return Truncate(text);
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "[新消息]";
        }

        private static string Preview(string? content, ChatMessageExtra? extra)
        {
            if (IsSticker(content))
                return "[表情]";
            var text = OneLine(content);
            if (text.Length > 0)
                return Truncate(text);
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "[新消息]";
        }

        private static string OneLine(string? content)
            => (content ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();

        private static string Truncate(string text)
            => text.Length > PreviewLength ? text[..PreviewLength] + "…" : text;
    }
}
