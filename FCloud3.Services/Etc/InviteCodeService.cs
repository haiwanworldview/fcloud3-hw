using System.Text.Json;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Etc
{
    /// <summary>
    /// 注册邀请码：管理端可设置多个邀请码，可设到期日或永久有效。
    /// 数据保存在 Data/InviteCodes/codes.json。
    /// </summary>
    public static class InviteCodeService
    {
        public static string BaseDir { get; set; } = "";

        private static readonly object FileLock = new();
        private static readonly Regex CodeRegex = new("^[A-Z0-9_-]{4,32}$");

        private static string FilePath => Path.Combine(BaseDir, "Data", "InviteCodes", "codes.json");

        public class Entry
        {
            public int Id { get; set; }
            public string Code { get; set; } = "";
            public string? ExpireDate { get; set; }
            public int CreatedBy { get; set; }
            public string Created { get; set; } = "";
        }

        public class ViewItem
        {
            public int Id { get; set; }
            public string Code { get; set; } = "";
            public string? ExpireDate { get; set; }
            public string Created { get; set; } = "";
            public bool Active { get; set; }
        }

        private class Store
        {
            public int NextId { get; set; } = 1;
            public List<Entry> Codes { get; set; } = [];
        }

        public static List<ViewItem> List()
        {
            lock (FileLock)
            {
                var store = ReadStore();
                var today = DateTime.Today;
                return store.Codes
                    .OrderByDescending(x => x.Id)
                    .Select(x => new ViewItem
                    {
                        Id = x.Id,
                        Code = x.Code,
                        ExpireDate = x.ExpireDate,
                        Created = x.Created,
                        Active = x.ExpireDate is null || today <= DateTime.ParseExact(x.ExpireDate, "yyyy-MM-dd", null)
                    })
                    .ToList();
            }
        }

        public static Entry? Find(int id)
        {
            lock (FileLock)
            {
                var entry = ReadStore().Codes.FirstOrDefault(x => x.Id == id);
                return entry is null ? null : Clone(entry);
            }
        }

        public static bool Create(string? code, string? expireDate, int uid, out Entry? created, out string? errmsg)
        {
            created = null;
            if (!TryNormalizeCode(code, out string normalized, out errmsg))
                return false;
            if (!TryNormalizeDate(expireDate, out string? normalizedDate, out errmsg))
                return false;

            lock (FileLock)
            {
                var store = ReadStore();
                if (store.Codes.Any(x => string.Equals(x.Code, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    errmsg = "该邀请码已存在";
                    return false;
                }
                var entry = new Entry
                {
                    Id = store.NextId++,
                    Code = normalized,
                    ExpireDate = normalizedDate,
                    CreatedBy = uid,
                    Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                };
                store.Codes.Add(entry);
                WriteStore(store);
                created = Clone(entry);
            }
            errmsg = null;
            return true;
        }

        public static bool Update(int id, string? code, string? expireDate, out Entry? before, out Entry? after, out string? errmsg)
        {
            before = null;
            after = null;
            if (!TryNormalizeCode(code, out string normalized, out errmsg))
                return false;
            if (!TryNormalizeDate(expireDate, out string? normalizedDate, out errmsg))
                return false;

            lock (FileLock)
            {
                var store = ReadStore();
                var entry = store.Codes.FirstOrDefault(x => x.Id == id);
                if (entry is null)
                {
                    errmsg = "找不到该邀请码";
                    return false;
                }
                if (store.Codes.Any(x => x.Id != id && string.Equals(x.Code, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    errmsg = "该邀请码已存在";
                    return false;
                }
                before = Clone(entry);
                entry.Code = normalized;
                entry.ExpireDate = normalizedDate;
                WriteStore(store);
                after = Clone(entry);
            }
            errmsg = null;
            return true;
        }

        public static bool Delete(int id, out Entry? removed, out string? errmsg)
        {
            removed = null;
            lock (FileLock)
            {
                var store = ReadStore();
                var entry = store.Codes.FirstOrDefault(x => x.Id == id);
                if (entry is null)
                {
                    errmsg = "找不到该邀请码";
                    return false;
                }
                removed = Clone(entry);
                store.Codes.Remove(entry);
                WriteStore(store);
            }
            errmsg = null;
            return true;
        }

        /// <summary>
        /// 校验邀请码当前是否有效；为空视为未填写，返回 true 但 used=null。
        /// </summary>
        public static bool Check(string? code, out Entry? used, out string? errmsg)
        {
            used = null;
            errmsg = null;
            string normalized = (code ?? "").Trim().ToUpperInvariant();
            if (normalized.Length == 0)
                return true;
            if (!CodeRegex.IsMatch(normalized))
            {
                errmsg = "邀请码无效或已过期";
                return false;
            }
            lock (FileLock)
            {
                var store = ReadStore();
                var entry = store.Codes.FirstOrDefault(x =>
                    string.Equals(x.Code, normalized, StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                {
                    errmsg = "邀请码无效或已过期";
                    return false;
                }
                if (entry.ExpireDate is not null)
                {
                    var expire = DateTime.ParseExact(entry.ExpireDate, "yyyy-MM-dd", null);
                    if (DateTime.Today > expire)
                    {
                        errmsg = "邀请码无效或已过期";
                        return false;
                    }
                }
                used = Clone(entry);
                return true;
            }
        }

        private static bool TryNormalizeCode(string? code, out string normalized, out string? errmsg)
        {
            normalized = (code ?? "").Trim().ToUpperInvariant();
            if (!CodeRegex.IsMatch(normalized))
            {
                errmsg = "邀请码应为4~32位字母、数字、下划线或短横线";
                return false;
            }
            errmsg = null;
            return true;
        }

        private static bool TryNormalizeDate(string? expireDate, out string? normalizedDate, out string? errmsg)
        {
            normalizedDate = null;
            if (!string.IsNullOrWhiteSpace(expireDate))
            {
                try
                {
                    var date = DateTime.ParseExact(expireDate.Trim(), "yyyy-MM-dd", null);
                    if (date < DateTime.Today)
                    {
                        errmsg = "有效期不能早于今天";
                        return false;
                    }
                    normalizedDate = date.ToString("yyyy-MM-dd");
                }
                catch
                {
                    errmsg = "有效期格式不正确";
                    return false;
                }
            }
            errmsg = null;
            return true;
        }

        private static Entry Clone(Entry x) => new()
        {
            Id = x.Id,
            Code = x.Code,
            ExpireDate = x.ExpireDate,
            CreatedBy = x.CreatedBy,
            Created = x.Created
        };

        private static Store ReadStore()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new Store();
                var text = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<Store>(text) ?? new Store();
            }
            catch
            {
                return new Store();
            }
        }

        private static void WriteStore(Store store)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(store, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        }
    }
}
