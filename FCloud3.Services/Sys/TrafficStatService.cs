using FCloud3.Entities.Sys;
using FCloud3.Repos.Sys;

namespace FCloud3.Services.Sys
{
    /// <summary>
    /// 站点流量统计聚合：按时间范围汇总总量、访问趋势、热门路径、状态码分布。
    /// </summary>
    public class TrafficStatService
    {
        private readonly TrafficRecordRepo _repo;
        private readonly DeploymentInfoService _deployment;

        public TrafficStatService(TrafficRecordRepo repo, DeploymentInfoService deployment)
        {
            _repo = repo;
            _deployment = deployment;
        }

        public static readonly Dictionary<string, string> Ranges = new()
        {
            ["1h"] = "最近 1 小时",
            ["3h"] = "最近 3 小时",
            ["12h"] = "最近 12 小时",
            ["1d"] = "最近 1 天",
            ["3d"] = "最近 3 天",
            ["7d"] = "最近 7 天",
            ["1m"] = "最近 1 个月",
            ["3m"] = "最近 3 个月",
            ["6m"] = "最近 6 个月",
            ["1y"] = "最近 1 年",
            ["all"] = "全部",
        };

        private static DateTime? ResolveStart(string? range)
        {
            var now = DateTime.Now;
            return range switch
            {
                "1h" => now.AddHours(-1),
                "3h" => now.AddHours(-3),
                "12h" => now.AddHours(-12),
                "1d" => now.AddDays(-1),
                "3d" => now.AddDays(-3),
                "7d" => now.AddDays(-7),
                "1m" => now.AddDays(-30),
                "3m" => now.AddDays(-90),
                "6m" => now.AddDays(-180),
                "1y" => now.AddDays(-365),
                _ => null,
            };
        }

        private static bool UseDayBucket(string? range) =>
            range is "1m" or "3m" or "6m" or "1y" or "all";

        public TrafficStatusDto GetStatus(string? range)
        {
            if (!Ranges.ContainsKey(range ?? "all"))
                range = "all";
            var start = ResolveStart(range);
            var records = _repo.InRange(start).ToList();
            var dayBucket = UseDayBucket(range);

            long reqBytes = records.Sum(x => x.ReqBytes);
            long respBytes = records.Sum(x => x.RespBytes);
            var pathCount = records.Select(x => x.Path).Distinct().Count();

            var trend = records
                .GroupBy(x => dayBucket ? new DateTime(x.Created.Year, x.Created.Month, x.Created.Day)
                                        : new DateTime(x.Created.Year, x.Created.Month, x.Created.Day, x.Created.Hour, 0, 0))
                .OrderBy(g => g.Key)
                .Select(g => new TrendPoint
                {
                    Time = g.Key,
                    Count = g.Count(),
                    Bytes = g.Sum(x => x.RespBytes),
                })
                .ToList();

            var topPaths = records
                .GroupBy(x => x.Path)
                .Select(g => new PathRankItem
                {
                    Path = g.Key,
                    Count = g.Count(),
                    Bytes = g.Sum(x => x.RespBytes),
                    AvgMs = g.Count() > 0 ? (int)Math.Round(g.Average(x => x.ElapsedMs)) : 0,
                })
                .OrderByDescending(x => x.Count)
                .Take(30)
                .ToList();

            var statusCodes = records
                .GroupBy(x => x.StatusCode)
                .Select(g => new StatusCodeItem
                {
                    Code = g.Key,
                    Count = g.Count(),
                    Bytes = g.Sum(x => x.RespBytes),
                })
                .OrderByDescending(x => x.Count)
                .ToList();

            var build = _deployment.GetBuild();
            return new TrafficStatusDto
            {
                Deploy = new DeployInfo
                {
                    Branch = build.Branch,
                    Commit = build.Commit,
                    CommitTime = build.CommitTime,
                    ServerStartTime = _deployment.ServerStartTime,
                },
                Totals = new TotalDto
                {
                    RequestCount = records.Count,
                    ReqBytes = reqBytes,
                    RespBytes = respBytes,
                    TotalBytes = reqBytes + respBytes,
                    PathCount = pathCount,
                },
                Trend = trend,
                TopPaths = topPaths,
                StatusCodes = statusCodes,
            };
        }
    }

    public class TrafficStatusDto
    {
        public DeployInfo Deploy { get; set; } = new();
        public TotalDto Totals { get; set; } = new();
        public List<TrendPoint> Trend { get; set; } = new();
        public List<PathRankItem> TopPaths { get; set; } = new();
        public List<StatusCodeItem> StatusCodes { get; set; } = new();
    }

    public class DeployInfo
    {
        public string Branch { get; set; } = "—";
        public string Commit { get; set; } = "—";
        public string CommitTime { get; set; } = "—";
        public DateTime ServerStartTime { get; set; }
    }

    public class TotalDto
    {
        public int RequestCount { get; set; }
        public long ReqBytes { get; set; }
        public long RespBytes { get; set; }
        public long TotalBytes { get; set; }
        public int PathCount { get; set; }
    }

    public class TrendPoint
    {
        public DateTime Time { get; set; }
        public int Count { get; set; }
        public long Bytes { get; set; }
    }

    public class PathRankItem
    {
        public string Path { get; set; } = "";
        public int Count { get; set; }
        public long Bytes { get; set; }
        public int AvgMs { get; set; }
    }

    public class StatusCodeItem
    {
        public int Code { get; set; }
        public int Count { get; set; }
        public long Bytes { get; set; }
    }
}
