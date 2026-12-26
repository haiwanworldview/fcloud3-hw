using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Files
{
    /// <summary>
    /// 用户自定义表情包：由用户上传，或由聊天图片/他人自定义表情保存而来，归属当前用户。
    /// </summary>
    [Index(nameof(CreatorUserId))]
    public class CustomSticker : IDbModel
    {
        public int Id { get; set; }
        [MaxLength(storePathNameMaxLength)]
        public string? StorePathName { get; set; }
        [MaxLength(nameMaxLength)]
        public string? Name { get; set; }

        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }

        public const int storePathNameMaxLength = 96;
        public const int nameMaxLength = 24;
    }
}
