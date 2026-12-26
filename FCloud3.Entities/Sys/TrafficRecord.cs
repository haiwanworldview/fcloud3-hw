using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Entities.Sys
{
    /// <summary>
    /// 单次 HTTP 请求的流量记录，用于后台站点状态统计
    /// </summary>
    [Index(nameof(Created))]
    [Index(nameof(Path))]
    public class TrafficRecord : IDbModel
    {
        public int Id { get; set; }
        /// <summary>请求路径（不含查询串，避免记录敏感参数）</summary>
        public string Path { get; set; } = "";
        /// <summary>HTTP 方法</summary>
        public string Method { get; set; } = "GET";
        /// <summary>响应状态码</summary>
        public int StatusCode { get; set; }
        /// <summary>请求字节数（应用层内容，不含请求头与 TLS 开销）</summary>
        public long ReqBytes { get; set; }
        /// <summary>响应字节数（应用层内容，不含响应头与 TLS 开销）</summary>
        public long RespBytes { get; set; }
        /// <summary>处理耗时（毫秒）</summary>
        public int ElapsedMs { get; set; }
        public int CreatorUserId { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Deleted { get; set; }
    }
}
