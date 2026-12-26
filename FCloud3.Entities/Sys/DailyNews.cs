namespace FCloud3.Entities.Sys
{
    /// <summary>
    /// 首页每日新闻配置（单行）：一条大事件（标题+链接+图片）+ 若干小新闻（标题+链接）
    /// </summary>
    public class DailyNews : IDbModel
    {
        public int Id { get; set; }
        /// <summary>大事件标题</summary>
        public string? MainTitle { get; set; }
        /// <summary>大事件链接词条路径（或外链URL）</summary>
        public string? MainLink { get; set; }
        /// <summary>大事件图片 FileItemId（可空，无图时前端隐藏图片区）</summary>
        public int? MainImageFileItemId { get; set; }
        /// <summary>小新闻列表 JSON 文本：[{"Title":"..","Link":".."}]</summary>
        public string? SmallNewsJson { get; set; }
        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
}
