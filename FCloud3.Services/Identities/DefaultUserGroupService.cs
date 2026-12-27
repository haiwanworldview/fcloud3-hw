using FCloud3.Entities.Identities;
using FCloud3.Repos.Identities;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 维护本站默认用户组「海岏团队」（固定 id 为 0）。
    /// 该组的成员完全由用户等级自动推导：会员及以上自动在组，低于会员自动离组，
    /// 因此用户的等级发生变化后调用 <see cref="SyncUser"/> 即可完成进出。
    /// </summary>
    public class DefaultUserGroupService(
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        UserRepo userRepo)
    {
        /// <summary>
        /// 确保默认组存在、组长为站长，并把全站成员校正到与等级一致
        /// </summary>
        /// <returns>被增删的成员关系条数</returns>
        public int EnsureAndSyncAll()
        {
            int adminId = AdminUserId();
            if (!userGroupRepo.DefaultGroupExists())
                userGroupRepo.CreateDefaultGroup(adminId);
            userGroupRepo.EnsureDefaultGroupOwner(adminId);
            return SyncAll();
        }

        /// <summary>
        /// 把全站成员校正到与等级一致：会员及以上在组，其余离组
        /// </summary>
        public int SyncAll()
        {
            var shouldBeMember = userRepo.Existing
                .Where(x => x.Type >= UserType.Member)
                .Select(x => x.Id)
                .ToHashSet();
            var relations = userToGroupRepo.Existing
                .Where(x => x.GroupId == UserGroup.DefaultGroupId)
                .ToList();
            int changed = 0;
            foreach (int uid in shouldBeMember)
            {
                if (relations.Any(r => r.UserId == uid))
                    continue;
                if (userToGroupRepo.AddUserToGroup(
                    uid, UserGroup.DefaultGroupId, false, out _))
                    changed++;
            }
            foreach (var relation in relations)
            {
                if (shouldBeMember.Contains(relation.UserId))
                    continue;
                if (userToGroupRepo.RemoveUserFromGroup(
                    relation.UserId, UserGroup.DefaultGroupId, out _))
                    changed++;
            }
            return changed;
        }

        /// <summary>
        /// 校正单个用户与默认组的关系：未注销且等级达标则自动加入，否则自动退出
        /// </summary>
        public void SyncUser(int userId)
        {
            if (userId <= 0)
                return;
            if (!userGroupRepo.DefaultGroupExists())
            {
                EnsureAndSyncAll();
                return;
            }
            //含已注销记录：注销后仍需把其旧关系移出默认组
            var user = userRepo.GetByIdIncludingDeleted(userId);
            if (user is null)
                return;
            var relation = userToGroupRepo.GetRelation(UserGroup.DefaultGroupId, userId);
            bool shouldBeMember = !user.Deleted && user.Type >= UserType.Member;
            if (shouldBeMember && relation is null)
                userToGroupRepo.AddUserToGroup(
                    userId, UserGroup.DefaultGroupId, false, out _);
            else if (!shouldBeMember && relation is not null)
                userToGroupRepo.RemoveUserFromGroup(
                    userId, UserGroup.DefaultGroupId, out _);
        }

        public bool IsDefaultGroupMember(int userId)
        {
            if (userId <= 0)
                return false;
            var relation = userToGroupRepo.GetRelation(UserGroup.DefaultGroupId, userId);
            return relation is not null && relation.Type.IsFormalMember();
        }

        private int AdminUserId()
        {
            var stationMaster = userRepo.Existing
                .FirstOrDefault(x => x.Type == UserType.StationMaster);
            if (stationMaster is not null)
                return stationMaster.Id;
            return userRepo.Existing.FirstOrDefault(
                x => x.Name != null && x.Name.ToLower() == "admin")?.Id ?? 0;
        }
    }
}
