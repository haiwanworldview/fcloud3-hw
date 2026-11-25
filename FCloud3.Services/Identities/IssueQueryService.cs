using FCloud3.Entities.Messages;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Wiki;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 管理员操作页的“查看问题”：隐藏词条、违规词条、被举报词条/评论、隐藏评论
    /// </summary>
    public class IssueQueryService(
        WikiItemRepo wikiItemRepo,
        CommentRepo commentRepo,
        UserRepo userRepo,
        OpRecordRepo opRecordRepo,
        WikiViolationService violationService)
    {
        public class IssueItem
        {
            public string Category { get; set; } = "";
            public string CategoryText { get; set; } = "";
            public int Id { get; set; }
            public int WikiId { get; set; }
            public int RecordId { get; set; }
            public string Title { get; set; } = "";
            public string Content { get; set; } = "";
            public string Detail { get; set; } = "";
            public string User { get; set; } = "";
            public string HiddenBy { get; set; } = "";
            public int HiddenById { get; set; }
            public string Status { get; set; } = "";
            public string LastOperationTime { get; set; } = "";
            public string UrlPathName { get; set; } = "";
        }

        private static string Trim(string? s, int len)
        {
            s = (s ?? "").Trim().Replace("\n", " ");
            return s.Length > len ? s[..len] + "..." : s;
        }

        private string UserName(int uid)
        {
            if (uid <= 0) return "";
            var u = userRepo.All.FirstOrDefault(x => x.Id == uid);
            if (u is null) return $"ID:{uid}";
            return u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? $"ID:{uid}");
        }

        private string WikiLastOp(int wikiId, DateTime fallback)
        {
            var op = opRecordRepo.All
                .Where(x => !x.Deleted && x.TargetType == OpRecordTargetType.WikiItem && x.ObjA == wikiId)
                .OrderByDescending(x => x.Created)
                .Select(x => (DateTime?)x.Created)
                .FirstOrDefault();
            return (op ?? fallback).ToString("yyyy-MM-dd HH:mm");
        }

        public List<IssueItem> List()
        {
            var items = new List<IssueItem>();

            // 1. 被隐藏的词条
            var hiddenWikis = wikiItemRepo.All.Where(x => !x.Deleted && x.Sealed).ToList();
            foreach (var w in hiddenWikis)
            {
                items.Add(new IssueItem
                {
                    Category = "hiddenWiki",
                    CategoryText = "被隐藏的词条",
                    Id = w.Id,
                    WikiId = w.Id,
                    Title = w.Title ?? "",
                    Detail = "该词条已被隐藏",
                    User = UserName(w.OwnerUserId),
                    Status = "已隐藏",
                    LastOperationTime = WikiLastOp(w.Id, w.Updated),
                    UrlPathName = w.UrlPathName ?? ""
                });
            }

            // 2. 有问题的词条（违规记录未消除）
            foreach (var v in violationService.ListActive())
            {
                var statusText = v.Status switch
                {
                    "active" => "整改中",
                    "review" => "待审核",
                    "hidden" => "超时已隐藏",
                    _ => v.Status
                };
                var detail = string.IsNullOrWhiteSpace(v.Clause)
                    ? $"具体原因：{v.Description}"
                    : $"违反条款：{v.Clause}；具体原因：{v.Description}";
                items.Add(new IssueItem
                {
                    Category = "violationWiki",
                    CategoryText = "有问题的词条",
                    Id = v.WikiId,
                    WikiId = v.WikiId,
                    RecordId = v.RecordId,
                    Title = v.WikiTitle,
                    Detail = detail,
                    Status = statusText,
                    LastOperationTime = v.LastOperationTime,
                    UrlPathName = wikiItemRepo.All.Where(x => x.Id == v.WikiId).Select(x => x.UrlPathName).FirstOrDefault() ?? ""
                });
            }

            // 3. 被举报的词条（按词条聚合）
            var wikiReports = commentRepo.All
                .Where(x => !x.Deleted && x.TargetType == CommentTargetType.WikiReport)
                .OrderByDescending(x => x.Created)
                .ToList();
            var wikiReportGroups = wikiReports.GroupBy(x => x.TargetObjId).ToList();
            foreach (var g in wikiReportGroups)
            {
                var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == g.Key && !x.Deleted);
                if (wiki is null) continue;
                var latest = g.First();
                items.Add(new IssueItem
                {
                    Category = "reportedWiki",
                    CategoryText = "被举报的词条",
                    Id = wiki.Id,
                    WikiId = wiki.Id,
                    RecordId = latest.Id,
                    Title = wiki.Title ?? "",
                    Detail = $"举报内容：{Trim(latest.Content, 80)}" + (g.Count() > 1 ? $"（共 {g.Count()} 条举报）" : ""),
                    User = UserName(latest.CreatorUserId),
                    Status = "举报待处理",
                    LastOperationTime = latest.Created.ToString("yyyy-MM-dd HH:mm"),
                    UrlPathName = wiki.UrlPathName ?? ""
                });
            }

            // 4. 被举报的评论（按评论聚合）
            var commentReports = commentRepo.All
                .Where(x => !x.Deleted && x.TargetType == CommentTargetType.CommentReport)
                .OrderByDescending(x => x.Created)
                .ToList();
            var commentReportGroups = commentReports.GroupBy(x => x.TargetObjId).ToList();
            foreach (var g in commentReportGroups)
            {
                var cmt = commentRepo.All.FirstOrDefault(x => x.Id == g.Key && !x.Deleted);
                if (cmt is null) continue;
                var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == cmt.TargetObjId && !x.Deleted);
                if (wiki is null) continue;
                var latest = g.First();
                items.Add(new IssueItem
                {
                    Category = "reportedComment",
                    CategoryText = "被举报的评论",
                    Id = cmt.Id,
                    WikiId = wiki.Id,
                    RecordId = latest.Id,
                    Title = wiki.Title ?? "",
                    Content = Trim(cmt.Content, 100),
                    Detail = $"举报理由：{Trim(latest.Content, 80)}" + (g.Count() > 1 ? $"（共 {g.Count()} 条举报）" : ""),
                    User = UserName(latest.CreatorUserId),
                    Status = "举报待处理",
                    LastOperationTime = latest.Created.ToString("yyyy-MM-dd HH:mm"),
                    UrlPathName = wiki.UrlPathName ?? ""
                });
            }

            // 5. 被隐藏的评论
            var hiddenComments = commentRepo.All
                .Where(x => !x.Deleted && x.TargetType == CommentTargetType.Wiki && x.HiddenByUser > 0)
                .OrderByDescending(x => x.Updated)
                .ToList();
            foreach (var c in hiddenComments)
            {
                var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == c.TargetObjId && !x.Deleted);
                if (wiki is null) continue;
                items.Add(new IssueItem
                {
                    Category = "hiddenComment",
                    CategoryText = "被隐藏的评论",
                    Id = c.Id,
                    WikiId = wiki.Id,
                    Title = wiki.Title ?? "",
                    Content = Trim(c.Content, 100),
                    Detail = "该评论已被隐藏，仅管理/超管可见",
                    HiddenBy = UserName(c.HiddenByUser),
                    HiddenById = c.HiddenByUser,
                    Status = "已隐藏",
                    LastOperationTime = c.Updated.ToString("yyyy-MM-dd HH:mm"),
                    UrlPathName = wiki.UrlPathName ?? ""
                });
            }

            return items.OrderByDescending(x => x.LastOperationTime).ToList();
        }

        /// <summary>
        /// 处理举报（软删除举报记录）
        /// </summary>
        public bool HandleReport(int reportId, out string? errmsg)
        {
            var report = commentRepo.GetById(reportId);
            if (report is null || report.Deleted)
            { errmsg = "找不到该举报"; return false; }
            if (report.TargetType != CommentTargetType.WikiReport && report.TargetType != CommentTargetType.CommentReport)
            { errmsg = "该记录不是举报"; return false; }
            // 同一对象的举报一并处理，避免列表里反复出现
            var ids = commentRepo.All
                .Where(x => !x.Deleted && x.TargetType == report.TargetType && x.TargetObjId == report.TargetObjId)
                .Select(x => x.Id).ToList();
            foreach (var id in ids)
                commentRepo.SoftRemove(id, out _);
            errmsg = null;
            return true;
        }
    }
}
