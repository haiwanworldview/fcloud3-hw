using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 全站退出登录：记录一个失效时间点，早于该时间签发的 JWT 全部视为失效。
    /// 状态保存在 Data/GlobalLogout/state.json，重启后仍然有效。
    /// </summary>
    public static class GlobalLogoutService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static long? _cutoff;

        private static string FilePath => Path.Combine(BaseDir, "Data", "GlobalLogout", "state.json");

        private class State
        {
            public long LogoutBefore { get; set; }
        }

        public static long GetLogoutBefore()
        {
            lock (FileLock)
            {
                if (_cutoff.HasValue)
                    return _cutoff.Value;
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var text = File.ReadAllText(FilePath);
                        var state = JsonSerializer.Deserialize<State>(text);
                        _cutoff = state?.LogoutBefore ?? 0;
                    }
                    else
                    {
                        _cutoff = 0;
                    }
                }
                catch
                {
                    _cutoff = 0;
                }
                return _cutoff.Value;
            }
        }

        public static void LogoutAll()
        {
            lock (FileLock)
            {
                var cutoff = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                var dir = Path.GetDirectoryName(FilePath);
                if (dir is not null)
                    Directory.CreateDirectory(dir);
                var text = JsonSerializer.Serialize(new State { LogoutBefore = cutoff });
                File.WriteAllText(FilePath, text);
                _cutoff = cutoff;
            }
        }

        /// <summary>
        /// token 的精确签发时间（毫秒）早于全站退出时间点则失效
        /// </summary>
        public static bool IsTokenRevokedAt(long issuedAtMs)
        {
            var cutoff = GetLogoutBefore();
            if (cutoff <= 0)
                return false;
            return issuedAtMs < cutoff;
        }
    }
}
