using System.Text.Json;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 限制指定用户登录：保存在 Data/LoginRestriction/restrictions.json。
    /// 取消限制后保留失效时间点，使限制前签发的 token 仍然失效，必须重新登录。
    /// </summary>
    public static class LoginRestrictionService
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();
        private static List<Restriction>? _cache;

        private static string FilePath => Path.Combine(BaseDir, "Data", "LoginRestriction", "restrictions.json");

        public class Restriction
        {
            public int UserId { get; set; }
            public string UserName { get; set; } = "";
            public int RestrictedBy { get; set; }
            public string RestrictedByName { get; set; } = "";
            public string RestrictedAt { get; set; } = "";
            public bool Active { get; set; }
            public long RevokedBefore { get; set; }
        }

        private static List<Restriction> All()
        {
            if (_cache is not null)
                return _cache;
            try
            {
                if (File.Exists(FilePath))
                {
                    var text = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<List<Restriction>>(text) ?? new();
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

        public static bool IsRestricted(int userId)
        {
            lock (FileLock)
            {
                return All().Any(x => x.UserId == userId && x.Active);
            }
        }

        /// <summary>
        /// 限制用户是否导致该 token 失效：限制期间全部失效；取消限制后，限制前签发的 token 仍失效
        /// </summary>
        public static bool IsTokenRevoked(int userId, long issuedAtMs)
        {
            lock (FileLock)
            {
                var r = All().FirstOrDefault(x => x.UserId == userId);
                if (r is null)
                    return false;
                if (r.Active)
                    return true;
                return issuedAtMs > 0 && issuedAtMs < r.RevokedBefore;
            }
        }

        public static bool Restrict(int userId, string userName, int operatorId, string operatorName, out string? errmsg)
        {
            lock (FileLock)
            {
                var list = All();
                var existing = list.FirstOrDefault(x => x.UserId == userId);
                if (existing is not null && existing.Active)
                {
                    errmsg = "该用户已经处于限制登录状态";
                    return false;
                }
                var now = DateTime.Now;
                if (existing is null)
                    list.Add(new Restriction
                    {
                        UserId = userId,
                        UserName = userName,
                        RestrictedBy = operatorId,
                        RestrictedByName = operatorName,
                        RestrictedAt = now.ToString("yyyy-MM-dd HH:mm"),
                        Active = true,
                        RevokedBefore = DateTimeOffset.Now.ToUnixTimeMilliseconds()
                    });
                else
                {
                    existing.UserName = userName;
                    existing.RestrictedBy = operatorId;
                    existing.RestrictedByName = operatorName;
                    existing.RestrictedAt = now.ToString("yyyy-MM-dd HH:mm");
                    existing.Active = true;
                    existing.RevokedBefore = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                }
                Save();
                errmsg = null;
                return true;
            }
        }

        public static bool Unrestrict(int userId, out string? errmsg)
        {
            lock (FileLock)
            {
                var r = All().FirstOrDefault(x => x.UserId == userId);
                if (r is null || !r.Active)
                {
                    errmsg = "该用户没有处于限制登录状态";
                    return false;
                }
                r.Active = false;
                r.RevokedBefore = DateTimeOffset.Now.ToUnixTimeMilliseconds();
                Save();
                errmsg = null;
                return true;
            }
        }

        public static List<Restriction> ListActive()
        {
            lock (FileLock)
            {
                return All().Where(x => x.Active).Select(x => new Restriction
                {
                    UserId = x.UserId,
                    UserName = x.UserName,
                    RestrictedBy = x.RestrictedBy,
                    RestrictedByName = x.RestrictedByName,
                    RestrictedAt = x.RestrictedAt,
                    Active = x.Active,
                    RevokedBefore = x.RevokedBefore
                }).ToList();
            }
        }
    }
}
