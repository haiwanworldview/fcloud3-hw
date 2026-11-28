using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 人机验证失败记录：保存在 Data/HumanVerificationFailure/failures.json，供管理面板查看。
    /// </summary>
    public static class HumanVerificationFailureLogService
    {
        public static string BaseDir { get; set; } = "";
        private const int MaxEntries = 500;
        private static readonly object FileLock = new();
        private static readonly object LocationLock = new();
        private static readonly Dictionary<string, string> LocationCache = new(StringComparer.OrdinalIgnoreCase);
        private static List<Entry>? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "HumanVerificationFailure", "failures.json");

        public class Entry
        {
            public long Id { get; set; }
            public string Ip { get; set; } = "";
            public string Location { get; set; } = "";
            public string Operation { get; set; } = "";
            public string UserState { get; set; } = "";
            public string Time { get; set; } = "";
            public string Method { get; set; } = "";
        }

        private static List<Entry> All()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<List<Entry>>(text) ?? new();
                }
                else
                {
                    _cache = new();
                }
            }
            catch
            {
                _cache = new();
            }
            return _cache;
        }

        private static void Save()
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_cache ?? new()));
        }

        private static string MethodText(string? challengeType) => challengeType switch
        {
            "slider" => "滑块",
            "icons" => "图形",
            "text" => "字符",
            _ => "未知"
        };

        private static string TrimTo(string? value, int maxLength)
        {
            var text = (value ?? "").Trim();
            return text.Length <= maxLength ? text : text[..maxLength];
        }

        public static void Record(string ip, string? operation, string? userState, string? challengeType)
        {
            var location = ResolveLocation(ip);
            var entry = new Entry
            {
                Ip = string.IsNullOrWhiteSpace(ip) ? "unknown" : TrimTo(ip, 64),
                Location = location,
                Operation = TrimTo(operation, 300) is { Length: > 0 } op ? op : "未知操作",
                UserState = TrimTo(userState, 200) is { Length: > 0 } state ? state : "未登录",
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Method = MethodText(challengeType)
            };

            lock (FileLock)
            {
                var list = All();
                entry.Id = list.Count == 0 ? 1 : list.Max(x => x.Id) + 1;
                list.Add(entry);
                if (list.Count > MaxEntries)
                    list.RemoveRange(0, list.Count - MaxEntries);
                Save();
            }
        }

        public static List<Entry> List(int take = 200)
        {
            lock (FileLock)
            {
                return All()
                    .OrderByDescending(x => x.Id)
                    .Take(Math.Clamp(take, 1, MaxEntries))
                    .ToList();
            }
        }

        private static string ResolveLocation(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return "未知";

            lock (LocationLock)
            {
                if (LocationCache.TryGetValue(ip, out var cached))
                    return cached;

                var location = ResolveLocationCore(ip);
                LocationCache[ip] = location;
                return location;
            }
        }

        private static string ResolveLocationCore(string ip)
        {
            if (!IPAddress.TryParse(ip, out var address))
                return "未知";
            if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();
                if (address.Equals(IPAddress.Loopback))
                    return "本机";
                if (bytes[0] == 10
                    || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                    || (bytes[0] == 192 && bytes[1] == 168)
                    || (bytes[0] == 169 && bytes[1] == 254))
                    return "内网";
                if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                    return "运营商内网";
            }
            else if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal)
                    return "内网";
            }

            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
                var url = $"http://ip-api.com/json/{Uri.EscapeDataString(ip)}?lang=zh-CN&fields=status,message,country,regionName,city";
                var json = http.GetStringAsync(url).GetAwaiter().GetResult();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.TryGetProperty("status", out var status) && status.GetString() == "success")
                {
                    var parts = new List<string>();
                    foreach (var key in new[] { "country", "regionName", "city" })
                    {
                        if (!root.TryGetProperty(key, out var value))
                            continue;
                        var text = (value.GetString() ?? "").Trim();
                        if (text.Length > 0 && !parts.Contains(text))
                            parts.Add(text);
                    }
                    if (parts.Count > 0)
                        return string.Join(" ", parts);
                }
            }
            catch
            {
                // 查询失败时仍保留失败记录，地点显示为未知
            }
            return "未知";
        }
    }
}
