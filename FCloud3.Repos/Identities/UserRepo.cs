using FCloud3.DbContexts;
using FCloud3.Entities.Identities;
using FCloud3.Entities.Sys;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Sys;
using Microsoft.EntityFrameworkCore;

namespace FCloud3.Repos.Identities
{
    public class UserRepo(
        FCloudContext context,
        ICommitingUserIdProvider userIdProvider)
        : RepoBaseCache<User, UserCacheModel>(context, userIdProvider)
    {
        /// <summary>包含已注销（软删除）用户，用于管理员查看注销前的资料</summary>
        public User? GetByIdIncludingDeleted(int id) => All.FirstOrDefault(x => x.Id == id);
        public User? GetByNameIncludingDeleted(string name) => All.FirstOrDefault(x => x.Name == name);
        public IQueryable<User> GetByName(string name)
        {
            return Existing.Where(x => x.Name == name);
        }
        public string? GetNameById(int id, int lengthLimit = int.MaxValue)
        {
            var name = Existing.Where(x=>x.Id == id).Select(x=>x.Name).FirstOrDefault();
            if (name == null)
                return null;
            if (name.Length > lengthLimit)
                return name.Substring(0, lengthLimit - 1) + "...";
            return name;
        }
        public int TryAddAndGetId(User item, out string? errmsg)
        {
            errmsg = null;
            if (All.Any(x => x.Name == item.Name))
            {
                errmsg = Existing.Any(x => x.Name == item.Name) ? "该用户名已经被占用" : "该用户名已被注销账户占用，无法再次注册";
                return 0;
            }
            base.Add(item);
            return item.Id;
        }
        public bool TryUpdate(User item, out string? errmsg)
        {
            errmsg = null;
            if (Existing.Any(x => x.Id != item.Id && x.Name == item.Name))
            {
                errmsg = "该用户名已经被占用";
                return false;
            }
            base.Update(item);
            return true;
        }

        /// <summary>
        /// 本站有且只能有 admin 一个站长：admin 固定为站长，其他站长降为超管
        /// </summary>
        public int EnforceUniqueAdminStationMaster()
        {
            var changed = 0;
            var users = Existing.AsEnumerable().Where(x =>
                x.Type == UserType.StationMaster
                || (x.Name?.Trim().Equals("admin", StringComparison.OrdinalIgnoreCase) == true
                    && x.Type != UserType.StationMaster)).ToList();
            foreach (var u in users)
            {
                bool isAdminName = u.Name?.Trim().Equals("admin", StringComparison.OrdinalIgnoreCase) == true;
                var target = isAdminName ? UserType.StationMaster : UserType.SuperAdmin;
                if (u.Type != target)
                {
                    u.Type = target;
                    base.Update(u);
                    changed++;
                }
            }
            return changed;
        }

        public void SetLastUpdateToNow()
        {
            int uid = _userIdProvider.Get();
            base.UpdateTime(uid);
        }
        public IQueryable<User> QuickSearch(string str)
        {
            return Existing
                .Where(x => x.Name != null && x.Name.Contains(str))
                .OrderBy(x => x.Name!.Length)
                .ThenByDescending(x => x.Updated);
        }

        protected override LastUpdateType GetLastUpdateType()
            => LastUpdateType.User;

        protected override IQueryable<UserCacheModel> ConvertToCacheModel(IQueryable<User> q)
        {
            return q.Select(x => new UserCacheModel(x.Id, x.Updated, x.Name, x.AvatarMaterialId, x.Type));
        }
    }

    public class UserCacheModel(
        int id, DateTime updated, string? name,
        int avatarMaterialId, UserType type)
        : CacheModelBase<User>(id, updated)
    {
        public UserType Type { get; } = type;
        public string? Name { get; } = name;
        public int AvatarMaterialId { get; } = avatarMaterialId;
    }
}
