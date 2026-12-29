using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 记录管理员高危安全操作（全部退出登录、限制登录、取消限制登录），供整合日志查询。
    /// </summary>
    public static class SecurityActionLogService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static List<Entry>? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "SecurityActionLog", "actions.json");

        public class Entry
        {
            public long Id { get; set; }
            public string Action { get; set; } = "";
            public int OperatorId { get; set; }
            public string OperatorName { get; set; } = "";
            public int TargetUserId { get; set; }
            public string TargetUserName { get; set; } = "";
            public string Detail { get; set; } = "";
            public string Time { get; set; } = "";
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

        private static void Record(string action, int operatorId, string? operatorName, int targetUserId = 0, string? targetUserName = "", string? detail = "")
        {
            lock (FileLock)
            {
                var list = All();
                var now = DateTime.Now;
                long nextId = list.Count == 0 ? 1 : list.Max(x => x.Id) + 1;
                list.Add(new Entry
                {
                    Id = nextId,
                    Action = action,
                    OperatorId = operatorId,
                    OperatorName = (operatorName ?? "").Trim(),
                    TargetUserId = targetUserId,
                    TargetUserName = (targetUserName ?? "").Trim(),
                    Detail = (detail ?? "").Trim(),
                    Time = now.ToString("yyyy-MM-dd HH:mm:ss")
                });
                Save();
            }
        }

        public static void RecordLogoutAll(int operatorId, string? operatorName)
            => Record("logoutAll", operatorId, operatorName);

        public static void RecordRestrict(int operatorId, string? operatorName, int targetUserId, string? targetUserName)
            => Record("restrict", operatorId, operatorName, targetUserId, targetUserName);

        public static void RecordUnrestrict(int operatorId, string? operatorName, int targetUserId, string? targetUserName)
            => Record("unrestrict", operatorId, operatorName, targetUserId, targetUserName);

        public static void RecordForceLogout(int operatorId, string? operatorName, int targetUserId, string? targetUserName)
            => Record("forceLogout", operatorId, operatorName, targetUserId, targetUserName);

        public static void RecordHumanVerification(int operatorId, string? operatorName, bool enabled)
            => RecordHumanVerification(operatorId, operatorName, enabled, null);

        public static void RecordHumanVerification(int operatorId, string? operatorName, bool enabled, string? detail)
            => Record("humanVerification", operatorId, operatorName, 0, enabled ? "启用" : "禁用", detail);

        /// <summary>保存/套用命名预设、单独配置等子项变更，也归入人机验证安全操作日志。</summary>
        public static void RecordHumanVerificationSub(int operatorId, string? operatorName, string subAction, string? detail)
            => Record("humanVerificationSub", operatorId, operatorName, 0, subAction, detail);

        public static void RecordEmailSettings(int operatorId, string? operatorName, bool enabled, string? smtpHost, string? fromAddress)
            => Record("emailSettings", operatorId, operatorName, 0, enabled ? "启用" : "停用",
                $"SMTP {smtpHost?.Trim()}；发件地址 {fromAddress?.Trim()}");

        public static void RecordAdminStatusAccess(int operatorId, string? operatorName, string? levelName, string? detail)
            => Record("adminStatusAccess", operatorId, operatorName, 0, levelName, detail);

        public static List<Entry> List(DateTime day)
        {
            lock (FileLock)
            {
                var start = day.Date;
                var end = start.AddDays(1);
                return All()
                    .Where(x => DateTime.TryParse(x.Time, out var t) && t >= start && t < end)
                    .OrderByDescending(x => x.Time)
                    .ToList();
            }
        }
    }
}
