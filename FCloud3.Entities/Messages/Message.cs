using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    [Index(nameof(ReceiverId), nameof(Read))]
    [Index(nameof(CreatorUserId))]
    public class Message:IDbModel
    {
        public int Id { get; set; }
        public int CreatorUserId { get; set; }
        public int ReceiverId { get; set; }
        [MaxLength(contentMaxLength)]
        public string? Content { get; set; }
        /// <summary>转发来源标注，例如“私聊 · 张三”“群聊 · 潮汐港务组”</summary>
        [MaxLength(forwardFromMaxLength)]
        public string? ForwardFrom { get; set; }
        public MessageContentType ContentType { get; set; }
        public bool Read { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        private const int contentMaxLength = 512;
        private const int forwardFromMaxLength = 100;
    }
    public enum MessageContentType:byte
    {
        Text = 0,
        Image = 1,
        File = 2,
        Voice = 3
    }
}
