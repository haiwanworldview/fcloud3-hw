using FCloud3.DbContexts;
using FCloud3.Entities.Sys;
using FCloud3.Repos.Etc;
using System.Text.Json;

namespace FCloud3.Repos.Sys
{
    public class UserConfigRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBase<UserConfig>(context, userIdProvider)
    {
        private readonly FCloudContext _context = context;
        private IQueryable<UserConfig> Mine(UserConfigType type)
            => Existing.Where(x => x.CreatorUserId == _userIdProvider.Get()
                && x.On == UserConfigOn.User && x.Type == type);

        public List<int> GetIntList(UserConfigType type)
        {
            if (_userIdProvider.Get() <= 0)
                return [];
            return GetIntListCore(Mine(type).OrderByDescending(x => x.Id)
                .Select(x => x.ValueStr0).FirstOrDefault());
        }

        /// <summary>读取指定用户（不是当前登录用户）的某项 id 列表配置，供发送消息时判断免打扰</summary>
        public List<int> GetIntListForUser(int userId, UserConfigType type)
        {
            if (userId <= 0)
                return [];
            var value = Existing
                .Where(x => x.CreatorUserId == userId
                    && x.On == UserConfigOn.User && x.Type == type)
                .OrderByDescending(x => x.Id)
                .Select(x => x.ValueStr0).FirstOrDefault();
            return GetIntListCore(value);
        }

        private static List<int> GetIntListCore(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return [];
            try
            {
                var ids = JsonSerializer.Deserialize<List<int>>(value) ?? [];
                //0 是合法目标：默认用户组的 Id 就是 0
                return ids.Where(x => x >= 0).Distinct().ToList();
            }
            catch
            {
                return [];
            }
        }

        public void SetIntList(UserConfigType type, IEnumerable<int> ids)
        {
            if (_userIdProvider.Get() <= 0)
                return;
            //0 是合法目标：默认用户组的 Id 就是 0
            var normalized = ids.Where(x => x >= 0).Distinct().ToList();
            var json = JsonSerializer.Serialize(normalized);
            var config = Mine(type).OrderByDescending(x => x.Id).FirstOrDefault();
            if (config is null)
            {
                Add(new UserConfig
                {
                    On = UserConfigOn.User,
                    Type = type,
                    ValueStr0 = json
                });
                return;
            }
            config.ValueStr0 = json;
            Update(config);
        }

        /// <summary>读取当前用户某项配置的数值（取最新一条）</summary>
        public int GetNum(UserConfigType type, int defaultValue = 0)
        {
            if (_userIdProvider.Get() <= 0)
                return defaultValue;
            var item = Mine(type).OrderByDescending(x => x.Id).FirstOrDefault();
            return item is null ? defaultValue : item.ValueNum0;
        }

        /// <summary>读取当前用户某项配置的字符串（取最新一条）</summary>
        public string? GetStr(UserConfigType type)
        {
            if (_userIdProvider.Get() <= 0)
                return null;
            return Mine(type).OrderByDescending(x => x.Id).Select(x => x.ValueStr0).FirstOrDefault();
        }

        /// <summary>写入当前用户某项配置</summary>
        public void Set(UserConfigType type, int numValue, string? strValue = null)
        {
            if (_userIdProvider.Get() <= 0)
                return;
            var item = Mine(type).OrderByDescending(x => x.Id).FirstOrDefault();
            if (item is null)
            {
                Add(new UserConfig
                {
                    On = UserConfigOn.User,
                    Type = type,
                    ValueNum0 = numValue,
                    ValueStr0 = strValue
                });
                return;
            }
            item.ValueNum0 = numValue;
            item.ValueStr0 = strValue;
            Update(item);
        }

        /// <summary>读取所有用户的某项配置（每个用户取最新一条），供后台任务使用</summary>
        public Dictionary<int, (int Num, string? Str)> GetForAllUsers(UserConfigType type)
        {
            var rows = Existing
                .Where(x => x.On == UserConfigOn.User && x.Type == type)
                .Select(x => new { x.CreatorUserId, x.Id, x.ValueNum0, x.ValueStr0 })
                .ToList();
            var result = new Dictionary<int, (int, string?)>();
            foreach (var group in rows.GroupBy(x => x.CreatorUserId))
            {
                var newest = group.OrderByDescending(x => x.Id).First();
                result[group.Key] = (newest.ValueNum0, newest.ValueStr0);
            }
            return result;
        }

        /// <summary>为指定用户写入配置（后台任务没有当前登录用户时使用）</summary>
        public void SetForUser(int userId, UserConfigType type, int numValue, string? strValue = null)
        {
            if (userId <= 0)
                return;
            var item = Existing
                .Where(x => x.CreatorUserId == userId && x.On == UserConfigOn.User && x.Type == type)
                .OrderByDescending(x => x.Id)
                .FirstOrDefault();
            var now = DateTime.Now;
            if (item is not null)
            {
                item.ValueNum0 = numValue;
                item.ValueStr0 = strValue;
                item.Updated = now;
                _context.SaveChanges();
                return;
            }
            _context.UserConfigs.Add(new UserConfig
            {
                On = UserConfigOn.User,
                Type = type,
                ValueNum0 = numValue,
                ValueStr0 = strValue,
                CreatorUserId = userId,
                Created = now,
                Updated = now
            });
            _context.SaveChanges();
        }

        public bool TogglePin(UserConfigType type, int targetId, bool pinned)
        {
            //默认用户组 id 为 0，因此这里不能用 <=0 判无效
            if (targetId < 0 || _userIdProvider.Get() <= 0)
                return false;
            var ids = GetIntList(type);
            bool changed;
            if (pinned)
            {
                changed = !ids.Contains(targetId);
                if (changed)
                    ids.Add(targetId);
            }
            else
            {
                changed = ids.Contains(targetId);
                ids.Remove(targetId);
            }
            if (changed)
                SetIntList(type, ids);
            return true;
        }
    }
}
