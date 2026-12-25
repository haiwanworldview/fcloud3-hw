using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    /// <summary>
    /// 私聊消息的可选扩展：单个附件和一条引用
    /// </summary>
    [Index(nameof(MessageId), IsUnique = true)]
    public class ChatMessageExtra : IDbModel
    {
        public int Id { get; set; }
        public int MessageId { get; set; }

        public ChatAttachmentType AttachmentType { get; set; }
        [MaxLength(storePathNameMaxLength)]
        public string? StorePathName { get; set; }
        [MaxLength(displayNameMaxLength)]
        public string? DisplayName { get; set; }
        public int ByteCount { get; set; }
        [MaxLength(mimeTypeMaxLength)]
        public string? MimeType { get; set; }

        public ChatQuoteType QuoteType { get; set; }
        public int QuoteTargetId { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        public const int storePathNameMaxLength = 96;
        public const int displayNameMaxLength = 96;
        public const int mimeTypeMaxLength = 64;
    }

    public enum ChatAttachmentType : byte
    {
        None = 0,
        File = 1,
        Image = 2,
        Voice = 3
    }

    public enum ChatQuoteType : byte
    {
        None = 0,
        File = 1,
        Material = 2,
        Wiki = 3,
        ChatMessage = 4,
        GroupMessage = 5
    }
}
