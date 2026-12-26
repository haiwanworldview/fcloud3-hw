using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    /// <summary>
    /// 群聊消息表情回应：一条消息 + 一个表情 + 一个回应者对应一条记录。
    /// 同一用户对同一消息重复点同一表情即切换（有则取消，无则添加），计数归 0 后前端不再展示标签。
    /// </summary>
    [Index(nameof(GroupMessageId), nameof(EmojiKey), nameof(CreatorUserId), IsUnique = true)]
    public class GroupMessageReaction : IDbModel
    {
        public int Id { get; set; }
        public int GroupMessageId { get; set; }
        [MaxLength(emojiKeyMaxLength)]
        public string EmojiKey { get; set; } = "";

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        public const int emojiKeyMaxLength = 24;
    }
}
