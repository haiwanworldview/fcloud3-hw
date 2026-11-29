using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;

namespace FCloud3.Services.Messages
{
    /// <summary>
    /// 用户主页“最近动态”的查看授权：
    /// 本人和站长可直接查看；其他查看者需向站长提交申请，经站长同意后按“查看者-目标用户”授权。
    /// </summary>
    public class RecentActivityAccessService(
        RecentActivityViewGrantRepo grantRepo,
        NotificationRepo notificationRepo,
        UserRepo userRepo,
        IOperatingUserIdProvider operatingUserIdProvider)
    {
        private readonly int _uid = operatingUserIdProvider.Get();

        public AccessStatus GetStatus(int targetUserId)
        {
            var target = targetUserId > 0
                ? userRepo.All.FirstOrDefault(x => x.Id == targetUserId)
                : null;
            var cur = _uid > 0 ? userRepo.CachedItemById(_uid) : null;
            var isSelf = target is not null && target.Id == _uid;
            var isStationMaster = cur?.Type == UserType.StationMaster;
            var approved = target is not null && grantRepo.IsGranted(_uid, targetUserId);
            var pending = target is not null && _uid > 0 && notificationRepo.All.Any(x =>
                !x.Deleted
                && x.Type == NotifType.RecentActivityRequest
                && x.Sender == _uid
                && x.Param1 == targetUserId
                && x.Param2 == _uid);

            if (target is null)
                return new AccessStatus(false, false, false, false, false, false,
                    "找不到该用户");
            if (target.Deleted && !isStationMaster)
                return new AccessStatus(false, false, false, false, false, false,
                    "该用户已注销，仅站长可查看");
            if (isSelf || isStationMaster)
                return new AccessStatus(true, approved, false, false, isSelf, isStationMaster, null);
            if (approved)
                return new AccessStatus(true, true, false, false, false, false, null);
            if (_uid <= 0)
                return new AccessStatus(false, false, false, false, false, false,
                    "请登录后申请查看");
            if (pending)
                return new AccessStatus(false, false, false, true, false, false,
                    "已提交申请，等待站长同意");
            return new AccessStatus(false, false, true, false, false, false,
                "该用户的最近动态需经站长同意后才能查看");
        }

        public bool Request(int targetUserId, out string? errmsg)
        {
            if (_uid <= 0)
            {
                errmsg = "请先登录";
                return false;
            }
            var cur = userRepo.CachedItemById(_uid);
            if (cur is null)
            {
                errmsg = "找不到当前用户";
                return false;
            }
            if (cur.Type == UserType.StationMaster)
            {
                errmsg = "站长可直接查看所有用户的最近动态";
                return false;
            }
            var target = userRepo.All.FirstOrDefault(x => x.Id == targetUserId);
            if (target is null || target.Deleted)
            {
                errmsg = target is null ? "找不到该用户" : "该用户已注销";
                return false;
            }
            if (targetUserId == _uid)
            {
                errmsg = "可以直接查看自己的最近动态";
                return false;
            }
            if (grantRepo.IsGranted(_uid, targetUserId))
            {
                errmsg = "站长已同意你的查看申请";
                return false;
            }
            var pending = notificationRepo.All.Any(x =>
                !x.Deleted
                && x.Type == NotifType.RecentActivityRequest
                && x.Sender == _uid
                && x.Param1 == targetUserId
                && x.Param2 == _uid);
            if (pending)
            {
                errmsg = "已提交过申请，请等待站长处理";
                return false;
            }
            var stationMasters = userRepo.Existing
                .Where(x => x.Type == UserType.StationMaster)
                .Select(x => x.Id)
                .ToList();
            if (stationMasters.Count == 0)
            {
                errmsg = "当前没有可处理申请的站长";
                return false;
            }
            foreach (var receiver in stationMasters.Distinct().Where(x => x != _uid))
            {
                notificationRepo.Add(new Notification
                {
                    Sender = _uid,
                    Receiver = receiver,
                    Type = NotifType.RecentActivityRequest,
                    Param1 = targetUserId,
                    Param2 = _uid,
                    Read = false
                });
            }
            errmsg = null;
            return true;
        }

        public bool Answer(int notificationId, bool accept, out string? errmsg)
        {
            var cur = _uid > 0 ? userRepo.CachedItemById(_uid) : null;
            if (cur?.Type != UserType.StationMaster)
            {
                errmsg = "只有站长可以处理最近动态查看申请";
                return false;
            }
            var notif = notificationRepo.All.FirstOrDefault(x =>
                x.Id == notificationId
                && !x.Deleted
                && x.Type == NotifType.RecentActivityRequest);
            if (notif is null)
            {
                errmsg = "找不到该申请";
                return false;
            }
            var targetUserId = notif.Param1;
            var viewerUserId = notif.Param2;
            var target = userRepo.All.FirstOrDefault(x => x.Id == targetUserId);
            var viewer = userRepo.All.FirstOrDefault(x => x.Id == viewerUserId);
            if (target is null || viewer is null)
            {
                errmsg = "申请中的用户不存在";
                return false;
            }
            if (accept)
                grantRepo.Grant(viewerUserId, targetUserId, _uid);

            var requestIds = notificationRepo.All
                .Where(x => !x.Deleted
                    && x.Type == NotifType.RecentActivityRequest
                    && x.Param1 == targetUserId
                    && x.Param2 == viewerUserId)
                .Select(x => x.Id)
                .ToList();
            notificationRepo.RemoveRangeByIds(requestIds);
            notificationRepo.Add(new Notification
            {
                Sender = _uid,
                Receiver = viewerUserId,
                Type = NotifType.RecentActivityResult,
                Param1 = targetUserId,
                Param2 = accept ? 1 : 0,
                Read = false
            });
            errmsg = null;
            return true;
        }

        public class AccessStatus(
            bool canView,
            bool approved,
            bool canRequest,
            bool pending,
            bool isSelf,
            bool isStationMaster,
            string? message)
        {
            public bool CanView { get; set; } = canView;
            public bool Approved { get; set; } = approved;
            public bool CanRequest { get; set; } = canRequest;
            public bool Pending { get; set; } = pending;
            public bool IsSelf { get; set; } = isSelf;
            public bool IsStationMaster { get; set; } = isStationMaster;
            public string? Message { get; set; } = message;
        }
    }
}
