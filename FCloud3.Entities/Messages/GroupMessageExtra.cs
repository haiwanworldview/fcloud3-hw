 using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    /// <summary>
    /// 组内群发消息的可选扩展：单个附件和一条引用
    /// </summary>
    [Index(nameof(GroupMessageId), IsUnique = true)]
    public class GroupMessageExtra : IDbModel
    {
        public int Id { get; set; }
        public int GroupMessageId { get; set; }

        public ChatAttachmentType AttachmentType { get; set; }
        [MaxLength(ChatMessageExtra.storePathNameMaxLength)]
        public string? StorePathName { get; set; }
        [MaxLength(ChatMessageExtra.displayNameMaxLength)]
        public string? DisplayName { get; set; }
        public int ByteCount { get; set; }
        [MaxLength(ChatMessageExtra.mimeTypeMaxLength)]
        public string? MimeType { get; set; }

        public ChatQuoteType QuoteType { get; set; }
        public int QuoteTargetId { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
}
