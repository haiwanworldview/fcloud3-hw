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
        private IQueryable<UserConfig> Mine(UserConfigType type)
            => Existing.Where(x => x.CreatorUserId == _userIdProvider.Get()
                && x.On == UserConfigOn.User && x.Type == type);

        public List<int> GetIntList(UserConfigType type)
        {
            if (_userIdProvider.Get() <= 0)
                return [];
            var value = Mine(type).OrderByDescending(x => x.Id)
                .Select(x => x.ValueStr0).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(value))
                return [];
            try
            {
                var ids = JsonSerializer.Deserialize<List<int>>(value) ?? [];
                return ids.Where(x => x > 0).Distinct().ToList();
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
            var normalized = ids.Where(x => x > 0).Distinct().ToList();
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
