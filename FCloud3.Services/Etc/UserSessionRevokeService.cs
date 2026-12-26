using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 强制下线：记录每个账号最近一次被退出全部登录态的时间点，早于该时间点签发的 JWT 全部视为失效。
    /// 状态保存在 Data/LogoutRevoke/state.json，重启后仍然有效。
    /// </summary>
    public static class UserSessionRevokeService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static Dictionary<int, long>? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "LogoutRevoke", "state.json");

        private static Dictionary<int, long> All()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<Dictionary<int, long>>(text) ?? new();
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

        /// <summary>
        /// 吊销指定账号在当前时间点之前签发的所有登录态（全部设备下线）
        /// </summary>
        public static void Revoke(int userId)
        {
            if (userId <= 0)
                return;
            lock (FileLock)
            {
                var list = All();
                list[userId] = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                Save();
            }
        }

        /// <summary>
        /// 该账号在强制下线时间点之前签发的 token 视为失效
        /// </summary>
        public static bool IsTokenRevoked(int userId, long issuedAtMs)
        {
            if (userId <= 0 || issuedAtMs <= 0)
                return false;
            lock (FileLock)
            {
                return All().TryGetValue(userId, out var cutoff) && issuedAtMs < cutoff;
            }
        }
    }
}
