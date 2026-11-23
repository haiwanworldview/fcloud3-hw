using FCloud3.Services.Etc;
using Microsoft.AspNetCore.Mvc;

namespace FCloud3.App.Controllers.Etc
{
    public class SiteStatisticsController(
        SiteStatisticsService siteStatisticsService,
        IWebHostEnvironment env) : Controller
    {
        private readonly SiteStatisticsService _siteStatisticsService = siteStatisticsService;
        private readonly IWebHostEnvironment _env = env;
        private static readonly object _visitLock = new();

        public IActionResult Get()
        {
            return this.ApiResp(_siteStatisticsService.Get());
        }

        /// <summary>
        /// 记录一次网站访问，返回今天的访问量。计数落在 Data/SiteVisit/visits.json，按日期存。
        /// </summary>
        /// <summary>
        /// 只读今天的访问量，不累加
        /// </summary>
        public IActionResult Today()
        {
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            long count = 0;
            var file = Path.Combine(_env.ContentRootPath, "Data", "SiteVisit", "visits.json");
            if (System.IO.File.Exists(file))
            {
                try
                {
                    var dict = System.Text.Json.JsonSerializer
                        .Deserialize<Dictionary<string, long>>(System.IO.File.ReadAllText(file));
                    if (dict is not null)
                        dict.TryGetValue(today, out count);
                }
                catch
                {
                    count = 0;
                }
            }
            return this.ApiResp(new { Date = today, Count = count });
        }

        public IActionResult Visit()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            long count;
            lock (_visitLock)
            {
                var dir = Path.Combine(_env.ContentRootPath, "Data", "SiteVisit");
                var file = Path.Combine(dir, "visits.json");
                var dict = new Dictionary<string, long>();
                if (System.IO.File.Exists(file))
                {
                    try
                    {
                        var text = System.IO.File.ReadAllText(file);
                        var parsed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, long>>(text);
                        if (parsed is not null)
                            dict = parsed;
                    }
                    catch
                    {
                        // 文件损坏则从零开始，不阻断访问计数
                        dict = new Dictionary<string, long>();
                    }
                }
                count = dict.TryGetValue(today, out var old) ? old + 1 : 1;
                dict[today] = count;
                // 只保留最近 90 天，避免文件无限增长
                var keepFrom = DateTime.Now.AddDays(-90).ToString("yyyy-MM-dd");
                foreach (var key in dict.Keys.Where(k => string.CompareOrdinal(k, keepFrom) < 0).ToList())
                    dict.Remove(key);
                Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(dict));
            }
            return this.ApiResp(new { Date = today, Count = count });
        }
    }
}
