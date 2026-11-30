using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    [Index(nameof(GroupId), nameof(Id))]
    public class GroupMessage : IDbModel
    {
        public int Id { get; set; }
        public int GroupId { get; set; }
        [MaxLength(contentMaxLength)]
        public string? Content { get; set; }
        /// <summary>被@的成员ID，逗号分隔，便于回看时稳定识别</summary>
        [MaxLength(mentionIdsMaxLength)]
        public string? MentionedUserIds { get; set; }
        /// <summary>转发来源标注，例如“私聊 · 张三”“群聊 · 潮汐港务组”</summary>
        [MaxLength(forwardFromMaxLength)]
        public string? ForwardFrom { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        private const int contentMaxLength = 512;
        private const int mentionIdsMaxLength = 256;
        private const int forwardFromMaxLength = 100;
    }
}
