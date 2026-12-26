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
using System.Text.Json.Serialization;
using System.Globalization;

namespace FCloud3.Services.Messages
{
    public class ChatService(
        ChatMessageRepo messageRepo,
        ChatMessageExtraRepo extraRepo,
        UserRepo userRepo,
        UserConfigRepo userConfigRepo,
        FileItemRepo fileItemRepo,
        MaterialRepo materialRepo,
        WikiItemRepo wikiItemRepo,
        IStorage storage,
        NotificationService notificationService,
        ChatModerationService chatModerationService,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        public const int MaxContentLength = 512;
        public const int PageSize = 40;
        public const int MaxImageBytes = 20 * 1024 * 1024;
        public const int MaxFileBytes = 200 * 1024 * 1024;
        public const int MaxVoiceBytes = 5 * 1024 * 1024;

        private static readonly HashSet<string> imageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp"
        };

        private static readonly HashSet<string> voiceExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".webm", ".opus", ".ogg", ".oga", ".mp3", ".wav", ".m4a", ".aac", ".oga"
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

            var extras = extraRepo.GetByMessageIds(recentMessages.Select(x => x.Id));
            var pinnedUserIds = userConfigRepo.GetIntList(UserConfigType.PinnedChats);
            var mutedUserIds = userConfigRepo.GetIntList(UserConfigType.MutedChats);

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
                        Preview(last.Content, extras.GetValueOrDefault(last.Id)),
                        last.Created,
                        unread,
                        pinnedUserIds.Contains(x.Key),
                        mutedUserIds.Contains(x.Key));
                })
                .OrderByDescending(x => x.LastTimeValue)
                .ToList();

            var peerIds = conversations.Select(x => x.UserId).Distinct().ToList();
            var users = userRepo.All
                .Where(x => peerIds.Contains(x.Id))
                .Select(x => new { x.Id, x.Name, x.Deleted, x.AvatarMaterialId })
                .ToList();
            var avatarMatIds = users.Select(x => x.AvatarMaterialId)
                .Where(x => x > 0).Distinct().ToList();
            var avatarPaths = materialRepo.Existing
                .Where(x => avatarMatIds.Contains(x.Id))
                .Select(x => new { x.Id, x.StorePathName }).ToList();

            foreach (var conversation in conversations)
            {
                var user = users.FirstOrDefault(x => x.Id == conversation.UserId);
                if (user is null)
                {
                    conversation.UserName = $"用户{conversation.UserId}";
                    conversation.Avatar = User.defaultAvatar;
                    continue;
                }
                conversation.UserName = user.Deleted
                    ? $"{user.Name}（已注销）"
                    : (user.Name ?? $"用户{conversation.UserId}");
                conversation.Avatar = AvatarUrl(
                    avatarPaths.FirstOrDefault(x => x.Id == user.AvatarMaterialId)?.StorePathName);
            }
            return conversations
                .OrderByDescending(x => x.Pinned)
                .ThenByDescending(x => x.LastTimeValue)
                .Take(100)
                .ToList();
        }

        public bool TrySetPinned(int peerUserId, bool pinned, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (peerUserId <= 0 || peerUserId == currentUserId)
            {
                errmsg = "请选择有效的聊天对象";
                return false;
            }
            var peer = userRepo.GetById(peerUserId);
            if (peer is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return false;
            }
            if (!userConfigRepo.TogglePin(UserConfigType.PinnedChats, peerUserId, pinned))
            {
                errmsg = "置顶状态保存失败";
                return false;
            }
            return true;
        }

        public bool TrySetMuted(int peerUserId, bool muted, out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (peerUserId <= 0 || peerUserId == currentUserId)
            {
                errmsg = "请选择有效的聊天对象";
                return false;
            }
            if (userRepo.GetById(peerUserId) is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return false;
            }
            if (!userConfigRepo.TogglePin(UserConfigType.MutedChats, peerUserId, muted))
            {
                errmsg = "免打扰状态保存失败";
                return false;
            }
            return true;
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

            var extras = extraRepo.GetByMessageIds(messages.Select(x => x.Id));
            var items = messages
                .Select(x => BuildMessageItem(x, currentUserId, extras.GetValueOrDefault(x.Id)))
                .ToList();

            result = new ChatHistoryResult(peerUserId, peer.Name ?? $"用户{peerUserId}", items, hasMore);
            result.Avatar = AvatarUrl(peer.AvatarMaterialId);
            result.PeerType = peer.Type;
            return true;
        }

        private const int SearchLimit = 100;

        public List<ChatMessageItem>? TrySearchHistory(
            int peerUserId, string? keyword, string? date, string? type, int senderId,
            out string? errmsg)
        {
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            if (peerUserId <= 0)
            {
                errmsg = "请选择聊天对象";
                return null;
            }
            if (peerUserId == currentUserId)
            {
                errmsg = "不能和自己私聊";
                return null;
            }
            var peer = userRepo.GetById(peerUserId);
            if (peer is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return null;
            }

            var query = messageRepo.Between(currentUserId, peerUserId).Where(x => !x.Deleted);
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
            var extras = extraRepo.GetByMessageIds(messages.Select(x => x.Id));
            IEnumerable<Message> matched = messages;
            if (type == "image")
                matched = messages.Where(x => extras.GetValueOrDefault(x.Id)?.AttachmentType == ChatAttachmentType.Image);
            else if (type == "file")
                matched = messages.Where(x => extras.GetValueOrDefault(x.Id)?.AttachmentType == ChatAttachmentType.File);

            return matched
                .Select(x => BuildMessageItem(x, currentUserId, extras.GetValueOrDefault(x.Id)))
                .ToList();
        }

        public bool TrySend(
            int receiverId,
            string? content,
            ChatQuoteType quoteType,
            int quoteTargetId,
            out ChatMessageItem? result,
            out string? errmsg)
        {
            result = null;
            errmsg = null;
            if (!chatModerationService.TryEnsureCanSend(out errmsg))
                return false;
            int currentUserId = operatingUserIdProvider.Get();
            if (!ValidateReceiver(receiverId, currentUserId, out errmsg))
                return false;

            string text = content?.Trim() ?? "";
            if (text.Length > MaxContentLength)
            {
                errmsg = $"单条消息不能超过{MaxContentLength}个字";
                return false;
            }
            if (!ValidateQuote(quoteType, quoteTargetId, currentUserId, receiverId, out errmsg))
                return false;
            if (text.Length == 0 && quoteType == ChatQuoteType.None)
            {
                errmsg = "不能发送空消息";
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
            ChatMessageExtra? extra = null;
            if (quoteType != ChatQuoteType.None)
            {
                extra = new ChatMessageExtra
                {
                    MessageId = id,
                    AttachmentType = ChatAttachmentType.None,
                    QuoteType = quoteType,
                    QuoteTargetId = quoteTargetId
                };
                extraRepo.Add(extra);
            }
            result = BuildMessageItem(message, currentUserId, extra);
            notificationService.PrivateChat(receiverId, id);
            return true;
        }

        public bool TrySendAttachment(
            int receiverId,
            string? content,
            string? displayName,
            long byteCount,
            Stream stream,
            ChatQuoteType quoteType,
            int quoteTargetId,
            out ChatMessageItem? result,
            out string? errmsg)
        {
            result = null;
            errmsg = null;
            if (!chatModerationService.TryEnsureCanSend(out errmsg))
                return false;
            int currentUserId = operatingUserIdProvider.Get();
            if (!ValidateReceiver(receiverId, currentUserId, out errmsg))
                return false;

            string text = content?.Trim() ?? "";
            if (text.Length > MaxContentLength)
            {
                errmsg = $"单条消息不能超过{MaxContentLength}个字";
                return false;
            }
            if (!ValidateQuote(quoteType, quoteTargetId, currentUserId, receiverId, out errmsg))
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
            MessageContentType contentType = isImage
                ? MessageContentType.Image
                : isVoice ? MessageContentType.Voice : MessageContentType.File;

            string storePathName = $"chat/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            if (!storage.Save(stream, storePathName, out errmsg))
                return false;

            var message = new Message
            {
                ReceiverId = receiverId,
                Content = text,
                ContentType = contentType,
                Read = false
            };
            int id = messageRepo.Add(message);
            var extra = new ChatMessageExtra
            {
                MessageId = id,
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
                extraRepo.Add(extra);
            }
            catch
            {
                storage.Delete(storePathName, out _);
                throw;
            }
            result = BuildMessageItem(message, currentUserId, extra);
            notificationService.PrivateChat(receiverId, id);
            return true;
        }

        public bool TryReadAttachment(int messageId, out ChatAttachmentReadResult? result, out string? errmsg)
        {
            result = null;
            errmsg = null;
            int currentUserId = operatingUserIdProvider.Get();
            var message = messageRepo.GetById(messageId);
            if (message is null
                || (message.CreatorUserId != currentUserId && message.ReceiverId != currentUserId))
            {
                errmsg = "找不到该附件，或无权下载";
                return false;
            }
            var extra = extraRepo.GetByMessageId(messageId);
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
            result = new ChatAttachmentReadResult(
                stream,
                extra.DisplayName ?? "附件",
                extra.MimeType ?? "application/octet-stream");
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
            notificationService.MarkPrivateChatRead(peerUserId);
            return true;
        }

        public int UnreadCount()
        {
            //免打扰的私聊不计入顶栏红点，未读数只在私聊列表里以灰点显示
            var mutedPeerIds = userConfigRepo.GetIntList(UserConfigType.MutedChats);
            return messageRepo.UnreadForCurrentUser
                .Where(x => !mutedPeerIds.Contains(x.CreatorUserId))
                .Count();
        }

        private bool ValidateReceiver(int receiverId, int currentUserId, out string? errmsg)
        {
            errmsg = null;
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
            if (userRepo.GetById(receiverId) is null)
            {
                errmsg = "找不到该用户，或该账户已注销";
                return false;
            }
            return true;
        }

        private bool ValidateQuote(
            ChatQuoteType quoteType,
            int quoteTargetId,
            int currentUserId,
            int peerUserId,
            out string? errmsg)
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
            if (quoteType == ChatQuoteType.ChatMessage)
            {
                var target = messageRepo.GetById(quoteTargetId);
                bool inConversation = target is not null
                    && ((target.CreatorUserId == currentUserId && target.ReceiverId == peerUserId)
                        || (target.CreatorUserId == peerUserId && target.ReceiverId == currentUserId));
                if (!inConversation)
                {
                    errmsg = "只能引用当前会话中的消息";
                    return false;
                }
                return true;
            }
            errmsg = "不支持的引用类型";
            return false;
        }

        private string AvatarUrl(string? storePathName)
        {
            return string.IsNullOrEmpty(storePathName) ? User.defaultAvatar : storage.FullUrl(storePathName);
        }

        private string AvatarUrl(int avatarMaterialId)
        {
            string? storePathName = avatarMaterialId > 0
                ? materialRepo.Existing.Where(x => x.Id == avatarMaterialId)
                    .Select(x => x.StorePathName).FirstOrDefault()
                : null;
            return AvatarUrl(storePathName);
        }

        private ChatMessageItem BuildMessageItem(Message message, int currentUserId, ChatMessageExtra? extra)
        {
            ChatAttachmentView? attachment = null;
            if (extra is not null && extra.AttachmentType != ChatAttachmentType.None)
            {
                attachment = new ChatAttachmentView(
                    extra.AttachmentType,
                    extra.DisplayName ?? "附件",
                    extra.ByteCount,
                    extra.MimeType ?? "application/octet-stream");
            }
            ChatQuoteView? quote = null;
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                quote = BuildQuoteView(extra.QuoteType, extra.QuoteTargetId, currentUserId);

            return new ChatMessageItem(
                message.Id,
                message.CreatorUserId == currentUserId,
                message.Content ?? "",
                message.Created,
                message.Read)
            {
                Attachment = attachment,
                Quote = quote,
                ForwardFrom = message.ForwardFrom
            };
        }

        private ChatQuoteView BuildQuoteView(ChatQuoteType type, int targetId, int currentUserId)
        {
            string typeText = type switch
            {
                ChatQuoteType.File => "文件",
                ChatQuoteType.Material => "素材",
                ChatQuoteType.Wiki => "词条",
                ChatQuoteType.ChatMessage => "聊天消息",
                _ => "引用"
            };

            if (type == ChatQuoteType.File)
            {
                FileItem? file = fileItemRepo.GetById(targetId);
                if (file is null)
                    return ChatQuoteView.Deleted(type, typeText, targetId);
                return new ChatQuoteView(type, typeText, targetId, file.DisplayName ?? "未命名文件")
                {
                    Subtitle = FormatSize(file.ByteCount),
                    Url = $"/viewFileItem/{file.Id}"
                };
            }
            if (type == ChatQuoteType.Material)
            {
                Material? material = materialRepo.GetById(targetId);
                if (material is null)
                    return ChatQuoteView.Deleted(type, typeText, targetId);
                string? src = string.IsNullOrEmpty(material.StorePathName)
                    ? null : storage.FullUrl(material.StorePathName);
                return new ChatQuoteView(type, typeText, targetId, material.Name ?? "未命名素材")
                {
                    Subtitle = material.Desc,
                    Src = src
                };
            }
            if (type == ChatQuoteType.Wiki)
            {
                WikiItem? wiki = wikiItemRepo.GetById(targetId);
                if (wiki is null)
                    return ChatQuoteView.Deleted(type, typeText, targetId);
                string? pathName = wiki.UrlPathName;
                return new ChatQuoteView(type, typeText, targetId, wiki.Title ?? "未命名词条")
                {
                    Subtitle = pathName is null ? null : $"/w/{pathName}",
                    Url = pathName is null ? null : $"/w/{pathName}"
                };
            }
            if (type == ChatQuoteType.ChatMessage)
            {
                Message? target = messageRepo.GetById(targetId);
                if (target is null)
                    return ChatQuoteView.Deleted(type, typeText, targetId);
                var targetExtra = extraRepo.GetByMessageId(targetId);
                return new ChatQuoteView(
                    type,
                    typeText,
                    targetId,
                    target.CreatorUserId == currentUserId ? "我" : "对方")
                {
                    Subtitle = target.Created.ToString("yyyy-MM-dd HH:mm"),
                    Preview = Preview(target.Content, targetExtra)
                };
            }
            return ChatQuoteView.Deleted(type, typeText, targetId);
        }

        private static string Preview(string? content, ChatMessageExtra? extra)
        {
            string text = (content ?? "")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();
            if (text.Length > 0)
                return text.Length > 60 ? text[..60] + "..." : text;
            if (extra?.AttachmentType == ChatAttachmentType.Image)
                return "[图片]";
            if (extra?.AttachmentType == ChatAttachmentType.Voice)
                return "[语音]";
            if (extra?.AttachmentType == ChatAttachmentType.File)
                return $"[文件] {extra.DisplayName}";
            if (extra is not null && extra.QuoteType != ChatQuoteType.None)
                return "[引用]";
            return "暂无消息";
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

        public class ChatConversationItem(
            int userId,
            string userName,
            string lastContent,
            DateTime lastTimeValue,
            int unreadCount,
            bool pinned,
            bool muted)
        {
            public int UserId { get; set; } = userId;
            public string UserName { get; set; } = userName;
            public string LastContent { get; set; } = lastContent;
            public string LastTime { get; set; } = lastTimeValue.ToString("yyyy-MM-dd HH:mm");
            public int UnreadCount { get; set; } = unreadCount;
            public bool Pinned { get; set; } = pinned;
            /// <summary>是否对当前用户免打扰</summary>
            public bool Muted { get; set; } = muted;
            public string Avatar { get; set; } = User.defaultAvatar;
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
            public string Avatar { get; set; } = User.defaultAvatar;
            public UserType PeerType { get; set; }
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
            public string Time { get; set; } = timeValue.ToString("yyyy-MM-dd HH:mm:ss");
            public bool Read { get; set; } = read;
            public ChatAttachmentView? Attachment { get; set; }
            public ChatQuoteView? Quote { get; set; }
            public string? ForwardFrom { get; set; }
        }

        public class ChatAttachmentView(
            ChatAttachmentType type,
            string displayName,
            int byteCount,
            string mimeType)
        {
            public ChatAttachmentType Type { get; set; } = type;
            public string DisplayName { get; set; } = displayName;
            public int ByteCount { get; set; } = byteCount;
            public string MimeType { get; set; } = mimeType;
        }

        public class ChatQuoteView(
            ChatQuoteType type,
            string typeText,
            int targetId,
            string title)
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

            public static ChatQuoteView Deleted(ChatQuoteType type, string typeText, int targetId)
            {
                return new ChatQuoteView(type, typeText, targetId, "引用内容已删除")
                {
                    Available = false
                };
            }
        }

        public class ChatAttachmentReadResult(Stream stream, string downloadName, string mimeType)
        {
            public Stream Stream { get; set; } = stream;
            public string DownloadName { get; set; } = downloadName;
            public string MimeType { get; set; } = mimeType;
        }
    }
}
