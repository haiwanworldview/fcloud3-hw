using System.Text.Json;
using FCloud3.Entities.Identities;

namespace FCloud3.Services.Sys
{
    /// <summary>
    /// 站点状态页的开放级别。保存在 Data/AdminStatus/access.json，不依赖数据库。
    /// 管理 / 超管 / 站长在任何级别下都可访问，不受以下配置限制。
    /// </summary>
    public enum AdminStatusAccessLevel
    {
        /// <summary>仅管理 / 超管 / 站长（默认）</summary>
        AdminOnly = 0,
        /// <summary>会员及以上可见</summary>
        Member = 1,
        /// <summary>已登录用户（游客及以上）可见</summary>
        Guest = 2,
        /// <summary>所有人可见，含未登录访客</summary>
        Anonymous = 3,
    }

    public static class AdminStatusAccessService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static AccessSetting? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "AdminStatus", "access.json");

        public class AccessSetting
        {
            public int Level { get; set; } = (int)AdminStatusAccessLevel.AdminOnly;
            public string Updated { get; set; } = "";
            public int UpdatedBy { get; set; }
            public string UpdatedByName { get; set; } = "";
        }

        private static AccessSetting ReadUnlocked()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    var parsed = JsonSerializer.Deserialize<AccessSetting>(text);
                    if (parsed is not null)
                    {
                        parsed.Level = NormalizeLevel(parsed.Level);
                        _cache = parsed;
                        return _cache;
                    }
                }
            }
            catch
            {
                //损坏的文件按默认处理
            }
            _cache = new AccessSetting();
            return _cache;
        }

        private static int NormalizeLevel(int level)
            => level switch
            {
                (int)AdminStatusAccessLevel.Member => (int)AdminStatusAccessLevel.Member,
                (int)AdminStatusAccessLevel.Guest => (int)AdminStatusAccessLevel.Guest,
                (int)AdminStatusAccessLevel.Anonymous => (int)AdminStatusAccessLevel.Anonymous,
                _ => (int)AdminStatusAccessLevel.AdminOnly,
            };

        /// <summary>当前开放级别（默认仅管理及以上）。</summary>
        public static AdminStatusAccessLevel GetLevel()
        {
            lock (FileLock)
            {
                return (AdminStatusAccessLevel)ReadUnlocked().Level;
            }
        }

        /// <summary>
        /// 判断给定身份能否访问站点状态页。管理 / 超管 / 站长始终放行。
        /// </summary>
        public static bool IsAllowed(int userId, UserType type)
        {
            //管理及以上不受开放级别限制
            if (type >= UserType.Admin)
                return true;

            return GetLevel() switch
            {
                AdminStatusAccessLevel.Anonymous => true,
                AdminStatusAccessLevel.Guest => userId > 0,
                AdminStatusAccessLevel.Member => type >= UserType.Member,
                _ => false,
            };
        }

        public static AccessSetting Read()
        {
            lock (FileLock)
            {
                var s = ReadUnlocked();
                return new AccessSetting
                {
                    Level = s.Level,
                    Updated = s.Updated,
                    UpdatedBy = s.UpdatedBy,
                    UpdatedByName = s.UpdatedByName,
                };
            }
        }

        public static bool Save(int level, int operatorId, string? operatorName, out string? errmsg)
        {
            errmsg = null;
            var normalized = NormalizeLevel(level);
            lock (FileLock)
            {
                var setting = ReadUnlocked();
                setting.Level = normalized;
                setting.Updated = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");
                setting.UpdatedBy = operatorId;
                setting.UpdatedByName = operatorName ?? "";
                var dir = Path.GetDirectoryName(FilePath);
                if (dir is not null)
                    Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(setting));
                _cache = setting;
            }
            return true;
        }

        public static string Describe(AdminStatusAccessLevel level) => level switch
        {
            AdminStatusAccessLevel.Member => "会员及以上可见",
            AdminStatusAccessLevel.Guest => "已登录用户可见",
            AdminStatusAccessLevel.Anonymous => "所有人可见",
            _ => "仅管理及以上可见",
        };
    }
}
