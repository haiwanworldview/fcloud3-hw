using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 入组申请与会员申请：申请时给组长/管理发通知，由组长（入组）或超管（会员）处理
    /// </summary>
    public class ApplicationService(
        UserRepo userRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        NotificationRepo notificationRepo,
        IOperatingUserIdProvider operatingUserIdProvider,
        DefaultUserGroupService defaultUserGroupService)
    {
        private readonly int _userId = operatingUserIdProvider.Get();

        private List<int> AdminReceivers()
        {
            return userRepo.Existing
                .Where(x => x.Type >= UserType.Admin)
                .Select(x => x.Id)
                .ToList();
        }

        public bool HasPendingMemberApply()
        {
            return notificationRepo.All.Any(x => !x.Deleted
                && x.Type == NotifType.MemberApply
                && x.Sender == _userId);
        }

        public bool HasPendingGroupJoin(int groupId)
        {
            return notificationRepo.All.Any(x => !x.Deleted
                && x.Type == NotifType.GroupJoinRequest
                && x.Sender == _userId && x.Param1 == groupId);
        }

        /// <summary>
        /// 申请加入用户组：给组长和所有管理/超管发通知
        /// </summary>
        public bool RequestJoinGroup(int groupId, out string? errmsg)
        {
            if (_userId <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            if (userGroupRepo.IsDefaultGroup(groupId))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组，会员及以上会自动加入，无需申请";
                return false;
            }
            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "找不到指定用户组";
                return false;
            }
            var relation = userToGroupRepo.GetRelation(groupId, _userId);
            if (relation is not null && relation.Type == UserToGroupType.Member)
            {
                errmsg = "你已在该用户组中";
                return false;
            }
            if (HasPendingGroupJoin(groupId))
            {
                errmsg = "已提交过申请，请等待组长处理";
                return false;
            }
            var receivers = new List<int> { group.OwnerUserId };
            receivers.AddRange(AdminReceivers());
            foreach (var r in receivers.Distinct().Where(x => x != _userId))
            {
                notificationRepo.Add(new Notification()
                {
                    Sender = _userId,
                    Receiver = r,
                    Type = NotifType.GroupJoinRequest,
                    Param1 = groupId,
                    Param2 = _userId,
                    Read = false
                });
            }
            errmsg = null;
            return true;
        }

        /// <summary>
        /// 处理入组申请：仅该组组长可操作
        /// </summary>
        public bool AnswerJoinRequest(int notificationId, bool accept, out string? errmsg)
        {
            var notif = notificationRepo.All
                .FirstOrDefault(x => x.Id == notificationId && !x.Deleted && x.Type == NotifType.GroupJoinRequest);
            if (notif is null)
            {
                errmsg = "找不到该申请";
                return false;
            }
            var groupId = notif.Param1;
            var applicant = notif.Param2;
            var group = userGroupRepo.GetById(groupId);
            if (group is null)
            {
                errmsg = "找不到指定用户组";
                return false;
            }
            if (group.OwnerUserId != _userId)
            {
                errmsg = "只有该组组长可以处理入组申请";
                return false;
            }
            if (accept)
            {
                var relation = userToGroupRepo.GetRelation(groupId, applicant);
                if (relation is null)
                {
                    if (!userToGroupRepo.AddUserToGroup(applicant, groupId, false, out errmsg))
                        return false;
                }
                else if (relation.Type == UserToGroupType.Inviting)
                {
                    if (!userToGroupRepo.AcceptInvitaion(applicant, groupId, out errmsg))
                        return false;
                }
            }
            else
            {
                var relation = userToGroupRepo.GetRelation(groupId, applicant);
                if (relation is not null && relation.Type == UserToGroupType.Inviting)
                    userToGroupRepo.RejectInvitaion(applicant, groupId, out _);
            }
            CloseGroupJoinRequests(groupId, applicant);
            notificationRepo.Add(new Notification()
            {
                Sender = _userId,
                Receiver = applicant,
                Type = NotifType.GroupJoinResult,
                Param1 = groupId,
                Param2 = accept ? 1 : 0,
                Read = false
            });
            errmsg = null;
            return true;
        }

        private void CloseGroupJoinRequests(int groupId, int applicant)
        {
            var ids = notificationRepo.All
                .Where(x => !x.Deleted && x.Type == NotifType.GroupJoinRequest
                    && x.Param1 == groupId && x.Param2 == applicant)
                .Select(x => x.Id)
                .ToList();
            notificationRepo.RemoveRangeByIds(ids);
        }

        /// <summary>
        /// 申请成为会员：给所有管理/超管发通知
        /// </summary>
        public bool RequestMember(out string? errmsg)
        {
            if (_userId <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            var me = userRepo.CachedItemById(_userId);
            if (me is null)
            {
                errmsg = "找不到当前用户";
                return false;
            }
            if (me.Type >= UserType.Member)
            {
                errmsg = "你当前身份无需申请成为会员";
                return false;
            }
            if (HasPendingMemberApply())
            {
                errmsg = "已提交过申请，请等待超管处理";
                return false;
            }
            foreach (var r in AdminReceivers().Where(x => x != _userId))
            {
                notificationRepo.Add(new Notification()
                {
                    Sender = _userId,
                    Receiver = r,
                    Type = NotifType.MemberApply,
                    Param1 = 0,
                    Param2 = _userId,
                    Read = false
                });
            }
            errmsg = null;
            return true;
        }

        /// <summary>
        /// 处理会员申请：仅超管可操作
        /// </summary>
        public bool AnswerMemberRequest(int notificationId, bool accept, out string? errmsg)
        {
            var cur = userRepo.CachedItemById(_userId);
            if (cur is null || cur.Type < UserType.SuperAdmin)
            {
                errmsg = "只有超管可以处理会员申请";
                return false;
            }
            var notif = notificationRepo.All
                .FirstOrDefault(x => x.Id == notificationId && !x.Deleted && x.Type == NotifType.MemberApply);
            if (notif is null)
            {
                errmsg = "找不到该申请";
                return false;
            }
            var applicant = notif.Param2;
            if (accept)
            {
                var user = userRepo.GetById(applicant);
                if (user is null)
                {
                    errmsg = "找不到该用户";
                    return false;
                }
                if (user.Type >= UserType.Member)
                {
                    errmsg = "该用户身份已变更，无需处理";
                    return false;
                }
                user.Type = UserType.Member;
                if (!userRepo.TryUpdate(user, out errmsg))
                    return false;
                //升级为会员后自动进入默认用户组
                defaultUserGroupService.SyncUser(applicant);
            }
            var ids = notificationRepo.All
                .Where(x => !x.Deleted && x.Type == NotifType.MemberApply && x.Param2 == applicant)
                .Select(x => x.Id)
                .ToList();
            notificationRepo.RemoveRangeByIds(ids);
            notificationRepo.Add(new Notification()
            {
                Sender = _userId,
                Receiver = applicant,
                Type = NotifType.MemberApplyResult,
                Param1 = 0,
                Param2 = accept ? 1 : 0,
                Read = false
            });
            errmsg = null;
            return true;
        }
    }
}
