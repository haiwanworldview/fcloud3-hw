using FCloud3.Entities.Files;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Services.Files.Storage.Abstractions;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Files
{
    public class CustomStickerService(
        CustomStickerRepo customStickerRepo,
        ChatMessageRepo chatMessageRepo,
        ChatMessageExtraRepo chatExtraRepo,
        GroupMessageRepo groupMessageRepo,
        GroupMessageExtraRepo groupExtraRepo,
        UserToGroupRepo userToGroupRepo,
        IStorage storage,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        private const long MaxUploadBytes = 2 * 1024 * 1024;
        private const string stickerBase = "material";

        private static readonly HashSet<string> allowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp"
        };

        private static readonly Regex customTokenPattern = new(@"^\[表情:custom:([^\]]+)\]$");

        public List<CustomStickerItem> ListMine()
        {
            int userId = operatingUserIdProvider.Get();
            return customStickerRepo.OfUser(userId)
                .OrderByDescending(x => x.Id)
                .Select(x => new CustomStickerItem(x, storage.FullUrl(x.StorePathName ?? "")))
                .ToList();
        }

        public int AddUpload(Stream stream, string formFileName, out string? errmsg)
        {
            string extension = Path.GetExtension(formFileName);
            if (!allowedExtensions.Contains(extension))
            {
                errmsg = "表情包仅支持 png/jpg/jpeg/gif/webp/bmp 图片";
                return 0;
            }
            using MemoryStream memory = new();
            stream.CopyTo(memory);
            if (memory.Length <= 0)
            {
                errmsg = "文件为空，无法上传";
                return 0;
            }
            if (memory.Length > MaxUploadBytes)
            {
                errmsg = "表情包图片不能超过2MB";
                return 0;
            }
            memory.Seek(0, SeekOrigin.Begin);

            string storePathName = SaveToStorage(memory, extension, out errmsg);
            if (storePathName is null)
                return 0;

            var sticker = new CustomSticker
            {
                Name = StickerName(formFileName),
                StorePathName = storePathName
            };
            return customStickerRepo.Add(sticker);
        }

        public int AddFromMessage(int messageId, bool isGroup, out string? errmsg)
        {
            int userId = operatingUserIdProvider.Get();
            string? sourcePathName;

            if (!isGroup)
            {
                var message = chatMessageRepo.GetById(messageId);
                if (message is null || (message.CreatorUserId != userId && message.ReceiverId != userId))
                {
                    errmsg = "找不到这条消息，或无权保存";
                    return 0;
                }
                sourcePathName = ResolvePrivateSource(messageId, message.Content, out errmsg);
            }
            else
            {
                var message = groupMessageRepo.GetById(messageId);
                if (message is null)
                {
                    errmsg = "找不到这条消息，或无权保存";
                    return 0;
                }
                if (userToGroupRepo.GetRelation(message.GroupId, userId) is null)
                {
                    errmsg = "你不在该群聊中，无权保存";
                    return 0;
                }
                sourcePathName = ResolveGroupSource(messageId, message.Content, out errmsg);
            }

            if (sourcePathName is null)
                return 0;

            Stream? sourceStream = storage.Read(sourcePathName);
            if (sourceStream is null)
            {
                errmsg = "原图已丢失，无法保存为表情";
                return 0;
            }
            using (sourceStream)
            {
                using MemoryStream copy = new();
                sourceStream.CopyTo(copy);
                if (copy.Length <= 0)
                {
                    errmsg = "原图为空，无法保存为表情";
                    return 0;
                }
                copy.Seek(0, SeekOrigin.Begin);

                string extension = Path.GetExtension(sourcePathName);
                if (!allowedExtensions.Contains(extension))
                    extension = ".png";

                string? newStorePathName = SaveToStorage(copy, extension, out errmsg);
                if (newStorePathName is null)
                    return 0;

                var sticker = new CustomSticker
                {
                    Name = "自定义表情",
                    StorePathName = newStorePathName
                };
                return customStickerRepo.Add(sticker);
            }
        }

        public bool Delete(int id, out string? errmsg)
        {
            int userId = operatingUserIdProvider.Get();
            var sticker = customStickerRepo.GetById(id);
            if (sticker is null || sticker.CreatorUserId != userId)
            {
                errmsg = "找不到该表情，或无权删除";
                return false;
            }
            if (!string.IsNullOrWhiteSpace(sticker.StorePathName))
                storage.Delete(sticker.StorePathName, out _);
            customStickerRepo.Remove(sticker);
            errmsg = null;
            return true;
        }

        private string? ResolvePrivateSource(int messageId, string? content, out string? errmsg)
        {
            var extra = chatExtraRepo.GetByMessageId(messageId);
            if (extra?.AttachmentType == ChatAttachmentType.Image && !string.IsNullOrWhiteSpace(extra.StorePathName))
            {
                errmsg = null;
                return extra.StorePathName;
            }
            return ResolveCustomSticker(content, out errmsg);
        }

        private string? ResolveGroupSource(int messageId, string? content, out string? errmsg)
        {
            var extra = groupExtraRepo.GetByMessageId(messageId);
            if (extra?.AttachmentType == ChatAttachmentType.Image && !string.IsNullOrWhiteSpace(extra.StorePathName))
            {
                errmsg = null;
                return extra.StorePathName;
            }
            return ResolveCustomSticker(content, out errmsg);
        }

        private string? ResolveCustomSticker(string? content, out string? errmsg)
        {
            var match = customTokenPattern.Match((content ?? "").Trim());
            if (!match.Success)
            {
                errmsg = "这条消息不是图片或表情，不能保存为表情";
                return null;
            }
            string fileName = match.Groups[1].Value;
            string storePathName = $"{stickerBase}/{fileName}";
            var sticker = customStickerRepo.GetByStorePathName(storePathName);
            if (sticker is null)
            {
                errmsg = "原表情已不存在，无法保存";
                return null;
            }
            errmsg = null;
            return sticker.StorePathName;
        }

        private string? SaveToStorage(Stream stream, string extension, out string? errmsg)
        {
            string storeName = Path.ChangeExtension(Path.GetRandomFileName(), extension.ToLowerInvariant());
            string storePathName = $"{stickerBase}/{storeName}";
            if (!storage.Save(stream, storePathName, out errmsg))
                return null;
            return storePathName;
        }

        private static string StickerName(string formFileName)
        {
            string withoutExt = Path.GetFileNameWithoutExtension(formFileName);
            return string.IsNullOrWhiteSpace(withoutExt) ? "自定义表情" : withoutExt.Length > CustomSticker.nameMaxLength ? withoutExt.Substring(0, CustomSticker.nameMaxLength) : withoutExt;
        }
    }

    public class CustomStickerItem
    {
        public CustomStickerItem(CustomSticker sticker, string src)
        {
            Id = sticker.Id;
            Name = sticker.Name ?? "自定义表情";
            Src = src;
        }
        public int Id { get; }
        public string Name { get; }
        public string Src { get; }
    }
}
