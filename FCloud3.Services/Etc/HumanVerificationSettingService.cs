using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 人机验证总开关：保存在 Data/HumanVerification/settings.json。
    /// 默认启用；关闭后登录、注册、找回密码和高危操作不再要求验证票据。
    /// </summary>
    public static class HumanVerificationSettingService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static Setting? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "HumanVerification", "settings.json");

        public class Setting
        {
            public bool Enabled { get; set; } = true;
            public string Updated { get; set; } = "";
            public int UpdatedBy { get; set; }
            public string UpdatedByName { get; set; } = "";
        }

        public static void ResetCache()
        {
            lock (FileLock)
            {
                _cache = null;
            }
        }

        private static Setting ReadUnlocked()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<Setting>(text) ?? new Setting();
                }
                else
                {
                    _cache = new Setting();
                }
            }
            catch
            {
                _cache = new Setting();
            }
            return _cache;
        }

        public static Setting Read()
        {
            lock (FileLock)
            {
                var setting = ReadUnlocked();
                return new Setting
                {
                    Enabled = setting.Enabled,
                    Updated = setting.Updated,
                    UpdatedBy = setting.UpdatedBy,
                    UpdatedByName = setting.UpdatedByName
                };
            }
        }

        public static bool IsEnabled()
        {
            lock (FileLock)
            {
                return ReadUnlocked().Enabled;
            }
        }

        public static bool SetEnabled(bool enabled, int operatorId, string? operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var old = ReadUnlocked();
                var data = new Setting
                {
                    Enabled = enabled,
                    Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    UpdatedBy = operatorId,
                    UpdatedByName = (operatorName ?? "").Trim()
                };
                try
                {
                    var dir = Path.GetDirectoryName(FilePath);
                    if (dir is not null)
                        Directory.CreateDirectory(dir);
                    var tempPath = FilePath + ".tmp";
                    File.WriteAllText(tempPath, JsonSerializer.Serialize(data));
                    File.Move(tempPath, FilePath, true);
                }
                catch
                {
                    // 写入失败时保留旧缓存，避免内存状态与磁盘不一致
                    _cache = old;
                    errmsg = "保存人机验证设置失败";
                    return false;
                }
                _cache = data;
                errmsg = null;
                return true;
            }
        }
    }
}
