using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Messages
{
    /// <summary>
    /// 站长同意某位查看者浏览某位用户主页“最近动态”的授权记录。
    /// 授权按“查看者-目标用户”一对关系保存，站长本人和用户本人无需授权。
    /// </summary>
    [Index(nameof(ViewerUserId), nameof(TargetUserId), IsUnique = true)]
    public class RecentActivityViewGrant : IDbModel
    {
        public int Id { get; set; }
        public int ViewerUserId { get; set; }
        public int TargetUserId { get; set; }
        public int ApprovedByUserId { get; set; }
        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
}
