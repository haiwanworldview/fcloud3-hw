using FCloud3.Entities.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Wiki;

namespace FCloud3.Services.Messages
{
    public class OpRecordService(
        OpRecordRepo opRecordRepo,
        UserRepo userRepo,
        RecentActivityAccessService recentActivityAccessService)
    {

        public OpRecordViewResult Get(int skip, int user)
        {
            var access = recentActivityAccessService.GetStatus(user);
            if (!access.CanView)
                return new OpRecordViewResult(access, []);
            if (user <= 0)
            {
                access.CanView = false;
                access.Message = "请指定要查看的用户";
                return new OpRecordViewResult(access, []);
            }
            var ops = opRecordRepo.TakeRange(skip, user).ToList();
            return new OpRecordViewResult(access, ToViewModels(ops));
        }

        public List<OpRecordViewModel> GetRecordsOfWiki(int wikiId)
        {
            var ops = opRecordRepo.Existing
                .Where(x => x.TargetType == OpRecordTargetType.WikiItem)
                .Where(x => x.ObjA == wikiId)
                .OrderByDescending(x => x.Id)
                .ToList();
            return ToViewModels(ops);
        }

        private List<OpRecordViewModel> ToViewModels(IEnumerable<OpRecord> records)
        {
            return records.Select(op =>
            {
                var u = userRepo.CachedItemById(op.CreatorUserId);
                return new OpRecordViewModel()
                {
                    Id = op.Id,
                    Content = op.Content,
                    OpType = op.OpType,
                    TargetType = op.TargetType,
                    TargetObjId = op.ObjA,
                    OtherObjId = op.ObjB,
                    UserId = op.CreatorUserId,
                    UserName = u?.Name ?? "??",
                    Time = op.Created.ToString("yyyy-MM-dd HH:mm")
                };
            }).ToList();
        }

        public class OpRecordViewResult(RecentActivityAccessService.AccessStatus access, List<OpRecordViewModel> items)
        {
            public bool CanView { get; set; } = access.CanView;
            public bool Approved { get; set; } = access.Approved;
            public bool CanRequest { get; set; } = access.CanRequest;
            public bool Pending { get; set; } = access.Pending;
            public bool IsSelf { get; set; } = access.IsSelf;
            public bool IsStationMaster { get; set; } = access.IsStationMaster;
            public string? Message { get; set; } = access.Message;
            public List<OpRecordViewModel> Items { get; set; } = items;
        }

        public class OpRecordViewModel
        {
            public int Id { get; set; }
            public string? Content { get; set; }
            public OpRecordOpType OpType { get; set; }
            public OpRecordTargetType TargetType { get; set; }
            public int TargetObjId { get; set; }
            public int OtherObjId { get; set; }
            public int UserId { get; set; }
            public string? UserName { get; set; }
            public string? Time { get; set; }
        }
    }
}
