using FCloud3.Entities.Files;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using System.Linq;
using FCloud3.Services.Etc;
using FCloud3.Services.Files.Storage.Abstractions;
using FCloud3.Services.Messages;

namespace FCloud3.Services.Identities
{
    public class UserGroupService
    {
        private readonly UserGroupRepo _userGroupRepo;
        private readonly UserToGroupRepo _userToGroupRepo;
        private readonly UserRepo _userRepo;
        private readonly MaterialRepo _materialRepo;
        private readonly IStorage _storage;
        private readonly int _userId;
        private readonly NotificationService _notificationService;
        private readonly DefaultUserGroupService _defaultGroup;

        public UserGroupService(
            IOperatingUserIdProvider userIdProvider,
            UserGroupRepo userGroupRepo,
            UserToGroupRepo userToGroupRepo,
            UserRepo userRepo,
            MaterialRepo materialRepo,
            IStorage storage,
            NotificationService notificationService,
            DefaultUserGroupService defaultGroup) 
        {
            _userGroupRepo = userGroupRepo;
            _userToGroupRepo = userToGroupRepo;
            _userRepo = userRepo;
            _materialRepo = materialRepo;
            _storage = storage;
            _userId = userIdProvider.Get();
            _notificationService = notificationService;
            _defaultGroup = defaultGroup;
        }
        public bool Create(string name, out string? errmsg)
        {
            if (name?.Trim() == UserGroup.DefaultGroupName)
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组，不能重复创建";
                return false;
            }
            var g = new UserGroup()
            {
                Name = name,
                OwnerUserId = _userId
            };
            var id = _userGroupRepo.TryAddAndGetId(g, out errmsg);
            if(id == 0)
                return false;
            return AddUserToGroup(_userId, id, false , out errmsg);
        }
        public UserGroup? GetById(int id, out string? errmsg)
        {
            errmsg = null;
            var res = _userGroupRepo.GetById(id);
            if (res is null)
                errmsg = "未能找到指定id的群组";
            return res;
        }
        public UserGroupListResult? GetList(string? searchGroupName, out string? errmsg)
        {
            //默认组成员由等级决定，先全量校正一次；其他组按当前用户实际等级校正，避免升级/降级后显示不一致
            _defaultGroup.SyncAll();
            var list = (from g in _userGroupRepo.Existing
                    from r in _userToGroupRepo.Existing
                    where g.Name != null && g.Name.Contains(searchGroupName??"")
                    where r.GroupId == g.Id
                    group new { r.UserId, r.Type } by new { g.Id, g.Name, g.AvatarMaterialId }
                    ).ToList();
            List<UserGroupListResult.UserGroupListResultItem> invitingMe = new();
            List<UserGroupListResult.UserGroupListResultItem> meIn = new();
            List<UserGroupListResult.UserGroupListResultItem> others = new();
            foreach(var grouping in list)
            {
                var model = new UserGroupListResult.UserGroupListResultItem()
                {
                    Id = grouping.Key.Id,
                    Name = grouping.Key.Name,
                    Avatar = AvatarUrl(grouping.Key.AvatarMaterialId),
                    MemberCount = grouping.Where(x=>x.Type.IsFormalMember()).Count()
                };
                var relatingMe = grouping.FirstOrDefault(x => x.UserId == _userId);
                if (relatingMe is not null)
                {
                    if (relatingMe.Type.IsInviting())
                        invitingMe.Add(model);
                    else if(relatingMe.Type.IsFormalMember())
                        meIn.Add(model);
                }
                else
                    others.Add(model);
            }
            invitingMe.Sort((x, y) => y.MemberCount - x.MemberCount);
            meIn.Sort((x, y) => y.MemberCount - x.MemberCount);
            others.Sort((x, y) => y.MemberCount - x.MemberCount);
            //默认用户组固定展示在最前（会员在上方“我所在的用户组”，其余用户在本站其他用户组）
            int defaultId = UserGroup.DefaultGroupId;
            bool searchHitsDefault = string.IsNullOrEmpty(searchGroupName)
                || UserGroup.DefaultGroupName.Contains(searchGroupName);
            if (searchHitsDefault)
            {
                var defaultItem = meIn.Concat(others).FirstOrDefault(x => x.Id == defaultId);
                if (defaultItem is null)
                {
                    defaultItem = new UserGroupListResult.UserGroupListResultItem()
                    {
                        Id = defaultId,
                        Name = UserGroup.DefaultGroupName,
                        Avatar = null,
                        MemberCount = _userToGroupRepo.Existing
                            .Count(x => x.GroupId == defaultId && x.Type == UserToGroupType.Member)
                    };
                }
                defaultItem.Name = UserGroup.DefaultGroupName;
                defaultItem.Avatar ??= UserGroup.DefaultGroupAvatar;
                invitingMe.RemoveAll(x => x.Id == defaultId);
                meIn.RemoveAll(x => x.Id == defaultId);
                others.RemoveAll(x => x.Id == defaultId);
                if (_defaultGroup.IsDefaultGroupMember(_userId))
                    meIn.Insert(0, defaultItem);
                else
                    others.Insert(0, defaultItem);
            }
            UserGroupListResult result = new()
            {
                InvitingMe = invitingMe,
                MeIn = meIn,
                Others = others
            };
            errmsg = null;
            return result;
        }
        public UserGroupDetailResult? GetDetail(int id, out string? errmsg)
        {
            //默认组成员由等级/注销状态自动维护，打开详情前全量校正一次，保证展示名单实时一致；其他组只校正当前用户
            if (_userGroupRepo.IsDefaultGroup(id))
                _defaultGroup.SyncAll();
            else
                _defaultGroup.SyncUser(_userId);
            var group = _userGroupRepo.GetById(id);
            if (group is null) 
            {
                errmsg = "找不到指定id的群组";
                return null; 
            }
            var relations =
                from r in _userToGroupRepo.Existing
                from u in _userRepo.Existing
                where r.GroupId == id
                where r.UserId == u.Id
                select new { u.Id, u.Name, r.Type, u.Updated, r.ShowLabel };
            var inviting = new List<UserGroupDetailResult.UserGroupDetailResultMemberItem>();
            var formalMembers = new List<UserGroupDetailResult.UserGroupDetailResultMemberItem>();
            var meShowItsLabel = false;
            relations.ToList().ForEach(x => {
                if(x.Id == _userId)
                    meShowItsLabel = meShowItsLabel || x.ShowLabel;
                var model = new UserGroupDetailResult.UserGroupDetailResultMemberItem()
                {
                    Id = x.Id,
                    Name = x.Name,
                    Type = x.Type,
                    UserUpdated = x.Updated
                };
                if (x.Type.IsInviting())
                    inviting.Add(model);
                else if (x.Type.IsFormalMember())
                    formalMembers.Add(model);
            });
            var owner = formalMembers.Find(x => x.Id == group.OwnerUserId);
            formalMembers.Sort((x, y) =>
            {
                int xIsOwner = x.Id == group.OwnerUserId ? 1 : 0;
                int yIsOwner = y.Id == group.OwnerUserId ? 1 : 0;
                if (xIsOwner != yIsOwner)
                    return yIsOwner - xIsOwner;
                return DateTime.Compare(y.UserUpdated, x.UserUpdated);
            });
            UserGroupDetailResult res = new()
            {
                Id = id,
                Name = group.Name,
                //默认用户组没有单独设置头像时，用站内 hw.png 作为组头像
                Avatar = AvatarUrl(group.AvatarMaterialId)
                    ?? (_userGroupRepo.IsDefaultGroup(id) ? UserGroup.DefaultGroupAvatar : null),
                Owner = owner?.Name,
                OwnerId = group.OwnerUserId,
                IsDefaultGroup = _userGroupRepo.IsDefaultGroup(id),
                //默认用户组由等级自动维护，不开放改名、邀请、转让、移出、解散等管理操作
                CanEdit = !_userGroupRepo.IsDefaultGroup(id) && group.OwnerUserId == _userId,
                CanInvite = !_userGroupRepo.IsDefaultGroup(id) && group.OwnerUserId == _userId,
                JoinPending = _notificationService.HasPendingGroupJoin(id, _userId),
                IsMember = formalMembers.Any(x => x.Id == _userId),
                MeShowItsLabel = meShowItsLabel,
                FormalMembers = formalMembers,
                Inviting = inviting
            };
            errmsg = null;
            return res;
        }
        public bool ReplaceAvatar(int id, int materialId, out string? errmsg)
        {
            var g = _userGroupRepo.GetById(id);
            if (g is null)
            {
                errmsg = "找不到指定群组";
                return false;
            }
            if (g.OwnerUserId != _userId)
            {
                errmsg = "只有组长可以设置用户组头像";
                return false;
            }
            if (materialId > 0 && _materialRepo.GetById(materialId) is null)
            {
                errmsg = "找不到指定的素材";
                return false;
            }
            g.AvatarMaterialId = materialId > 0 ? materialId : 0;
            return _userGroupRepo.TryUpdate(g, out errmsg);
        }
        private string? AvatarUrl(int materialId)
        {
            if (materialId <= 0)
                return null;
            var storePathName = _materialRepo.GetById(materialId)?.StorePathName;
            return string.IsNullOrWhiteSpace(storePathName) ? null : _storage.FullUrl(storePathName);
        }
        public bool EditInfo(int id,string? name,out string? errmsg)
        {
            if (_userGroupRepo.IsDefaultGroup(id))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组，名称和资料不能修改";
                return false;
            }
            if (name?.Trim() == UserGroup.DefaultGroupName)
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组的名称，其他用户组不能使用";
                return false;
            }
            var g = _userGroupRepo.GetById(id);
            if(g is null)
            {
                errmsg = "找不到指定群组";
                return false;
            }
            g.Name = name;
            return _userGroupRepo.TryUpdate(g, out errmsg);
        }
        public bool SetShowLabel(int id, bool showLabel, out string? errmsg) 
        {
            return _userToGroupRepo.SetShowLabel(_userId, id, showLabel, out errmsg);
        }
        public bool AddUserToGroup(int userId, int groupId, bool needAudit, out string? errmsg)
        {
            if (_userGroupRepo.IsDefaultGroup(groupId))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”的成员由用户等级自动维护，无需邀请或手动加入";
                return false;
            }
            var s = _userToGroupRepo.AddUserToGroup(userId, groupId, needAudit, out errmsg);
            if (s && needAudit)
            {
                _notificationService.UserGroupInvite(groupId, userId);
            }
            return s;
        }
        public bool AnswerInvitaion(int groupId, bool accept, out string? errmsg)
        {
            if (accept)
                return _userToGroupRepo.AcceptInvitaion(_userId, groupId, out errmsg);
            else
                return _userToGroupRepo.RejectInvitaion(_userId, groupId, out errmsg);
        }
        public bool RemoveUserFromGroup(int userId, int groupId, out string? errmsg)
        {
            if (_userGroupRepo.IsDefaultGroup(groupId))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”的成员由用户等级自动维护，不能移出成员";
                return false;
            }
            var owner = _userGroupRepo.GetOwnerIdById(groupId);
            if (owner == userId)
            {
                errmsg = "组长禁止移出自己";
                return false;
            }
            return _userToGroupRepo.RemoveUserFromGroup(userId, groupId, out errmsg);
        }
        public bool TransferOwner(int groupId, int newOwnerId, out string? errmsg)
        {
            errmsg = null;
            if (_userGroupRepo.IsDefaultGroup(groupId))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”的组长固定为站长，不能转让组长";
                return false;
            }
            var g = _userGroupRepo.GetById(groupId);
            if (g is null)
            {
                errmsg = "找不到指定群组";
                return false;
            }
            if (g.OwnerUserId != _userId)
            {
                errmsg = "只有组长可以转让组长";
                return false;
            }
            if (newOwnerId == g.OwnerUserId)
            {
                errmsg = "该用户已经是组长";
                return false;
            }
            if (_userRepo.GetById(newOwnerId) is null)
            {
                errmsg = "找不到指定的用户";
                return false;
            }
            var relation = _userToGroupRepo.GetRelation(groupId, newOwnerId);
            if (relation is null || !relation.Type.IsFormalMember())
            {
                errmsg = "只能转让给本组的正式成员";
                return false;
            }
            g.OwnerUserId = newOwnerId;
            var ok = _userGroupRepo.TryUpdate(g, out errmsg);
            if (ok)
                _notificationService.HighRiskAction(NotificationService.HighRiskActionKind.TransferGroup, groupId);
            return ok;
        }
        public bool Leave(int groupId, out string? errmsg)
        {
            if (_userGroupRepo.IsDefaultGroup(groupId))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组，会员及以上的成员会自动加入，不能主动退出";
                return false;
            }
            var owner = _userGroupRepo.GetOwnerIdById(groupId);
            if(owner == _userId)
            {
                errmsg = "暂不支持群主退出";
                return false;
            }
            return RemoveUserFromGroup(_userId, groupId, out errmsg);
        }
        public bool Dissolve(int id,out string? errmsg)
        {
            if (_userGroupRepo.IsDefaultGroup(id))
            {
                errmsg = $"“{UserGroup.DefaultGroupName}”是本站默认用户组，不能被解散";
                return false;
            }
            var g = _userGroupRepo.GetById(id);
            if (g is null)
            {
                errmsg = "找不到指定群组";
                return false;
            }
            _userToGroupRepo.RemoveGroup(id);
            _userGroupRepo.Remove(g);
            _notificationService.HighRiskAction(NotificationService.HighRiskActionKind.DissolveGroup, id);
            errmsg = null;
            return true;
        }
        public class UserGroupListResult
        {
            public List<UserGroupListResultItem>? InvitingMe { get; set; }
            public List<UserGroupListResultItem>? MeIn { get; set; }
            public List<UserGroupListResultItem>? Others { get; set; }
            public class UserGroupListResultItem
            {
                public int Id { get; set; }
                public string? Name { get; set; }
                public string? Avatar { get; set; }
                public int MemberCount { get; set; }
            }
        }
        public class UserGroupDetailResult
        {
            public int Id { get; set; }
            public bool IsDefaultGroup { get; set; }
            public string? Name { get; set; }
            public string? Avatar { get; set; }
            public string? Owner { get; set; }
            public int OwnerId { get; set; }
            public bool CanEdit { get; set; }
            public bool CanInvite { get; set; }
            public bool IsMember { get; set; }
            public bool JoinPending { get; set; }
            public bool MeShowItsLabel { get; set; }
            public List<UserGroupDetailResultMemberItem>? Inviting { get; set; }
            public List<UserGroupDetailResultMemberItem>? FormalMembers { get; set; } 
            public class UserGroupDetailResultMemberItem
            {
                public int Id { get; set; }
                public UserToGroupType Type { get; set; }
                public string? Name { get; set; }
                public DateTime UserUpdated { get; set; }
            }
        }
    }
}
