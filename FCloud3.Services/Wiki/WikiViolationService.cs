using System.Text.Json;
using FCloud3.Entities.Messages;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Etc;

namespace FCloud3.Services.Wiki
{
    /// <summary>
    /// 词条违规提醒：文件保存在 Data/WikiViolation/violations.json
    /// 状态：active 整改中 / review 已修改待审核 / hidden 超时已隐藏 / resolved 已消除
    /// </summary>
    public class WikiViolationService(
        WikiItemRepo wikiItemRepo,
        UserRepo userRepo,
        CommentRepo commentRepo,
        NotificationRepo notificationRepo,
        IOperatingUserIdProvider userIdProvider,
        WikiItemService wikiItemService)
    {
        public static string BaseDir { get; set; } = "";
        private static readonly object FileLock = new();

        private static string FilePath => Path.Combine(BaseDir, "Data", "WikiViolation", "violations.json");

        public class Record
        {
            public int Id { get; set; }
            public int WikiId { get; set; }
            public string Clause { get; set; } = "";
            public string Description { get; set; } = "";
            public int Hours { get; set; }
            public DateTime Started { get; set; }
            public DateTime Deadline { get; set; }
            public string Status { get; set; } = "active";
            public bool SealedByViolation { get; set; }
            public int CreatedBy { get; set; }
            public int NoticeCommentId { get; set; }
            public DateTime? SubmittedAt { get; set; }
            public DateTime Updated { get; set; }
        }

        public class View
        {
            public bool HasViolation { get; set; }
            public string Status { get; set; } = "";
            public string Clause { get; set; } = "";
            public string Description { get; set; } = "";
            public int Hours { get; set; }
            public string Deadline { get; set; } = "";
            public double RemainingHours { get; set; }
            public string WikiTitle { get; set; } = "";
            public int RecordId { get; set; }
            public int WikiId { get; set; }
            public string LastOperationTime { get; set; } = "";
        }

        private static List<Record> ReadAll()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new List<Record>();
                var text = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<List<Record>>(text) ?? new List<Record>();
            }
            catch
            {
                return new List<Record>();
            }
        }

        private static void WriteAll(List<Record> records)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (dir is not null)
                Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(records));
        }

        private static string Clean(string v)
        {
            v = (v ?? "").Trim();
            return v.TrimEnd('。', '.', '，', ',', '；', ';');
        }

        private static string OwnerMessage(Record r)
        {
            var clause = Clean(r.Clause);
            var description = Clean(r.Description);
            var sb = new System.Text.StringBuilder();
            if (!string.IsNullOrWhiteSpace(r.Clause))
                sb.Append($"违反了“{clause}”，");
            sb.Append($"具体原因为“{description}”，修改时限为{r.Hours}小时，请您尽快更改，超过时限未更改词条将被隐藏。");
            return sb.ToString();
        }

        private void NotifyOwner(Record r, int ownerId)
        {
            if (ownerId <= 0)
                return;
            var cmt = new Comment
            {
                TargetType = CommentTargetType.WikiReminder,
                TargetObjId = r.WikiId,
                ReplyingTo = 0,
                Rate = 0,
                Content = OwnerMessage(r),
                HiddenByUser = 0
            };
            var cid = commentRepo.TryAddAndGetId(cmt, out _);
            if (cid <= 0)
                return;
            //先关掉这条词条旧的违规通知
            var oldIds = notificationRepo.All
                .Where(x => !x.Deleted && x.Type == NotifType.WikiReminder
                    && x.Param1 == r.WikiId && x.Receiver == ownerId)
                .Select(x => x.Id).ToList();
            if (oldIds.Count > 0)
                notificationRepo.RemoveRangeByIds(oldIds);
            r.NoticeCommentId = cid;
            notificationRepo.Add(new Notification
            {
                Sender = userIdProvider.Get(),
                Type = NotifType.WikiReminder,
                Receiver = ownerId,
                Param1 = r.WikiId,
                Param2 = cid,
                Read = false
            });
        }

        private void NotifyAdminsReview(Record r)
        {
            var sender = wikiItemRepo.All.Where(x => x.Id == r.WikiId).Select(x => x.OwnerUserId).FirstOrDefault();
            var admins = userRepo.All
                .Where(x => !x.Deleted && x.Type >= UserType.Admin)
                .Select(x => x.Id).ToList();
            foreach (var adminId in admins)
            {
                if (adminId == sender)
                    continue;
                notificationRepo.Add(new Notification
                {
                    Sender = sender,
                    Type = NotifType.ViolationReview,
                    Receiver = adminId,
                    Param1 = r.WikiId,
                    Param2 = r.Id,
                    Read = false
                });
            }
        }

        private void CloseReviewNotifications(Record r)
        {
            var ids = notificationRepo.All
                .Where(x => !x.Deleted && x.Type == NotifType.ViolationReview
                    && x.Param2 == r.Id)
                .Select(x => x.Id).ToList();
            if (ids.Count > 0)
                notificationRepo.RemoveRangeByIds(ids);
        }

        private void SealIfNeeded(Record r, string status)
        {
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
            if (wiki is null)
                return;
            if (!wiki.Sealed)
            {
                if (wikiItemService.SetSealed(wiki.Id, true, out _))
                    r.SealedByViolation = true;
            }
            r.Status = status;
        }

        private void UnsealIfNeeded(Record r)
        {
            if (!r.SealedByViolation)
                return;
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
            if (wiki is not null && wiki.Sealed)
                wikiItemService.SetSealed(wiki.Id, false, out _);
            r.SealedByViolation = false;
        }

        /// <summary>
        /// 是否超时，超时的自动隐藏
        /// </summary>
        private bool HideIfOverdue(Record r)
        {
            if (r.Status != "active")
                return false;
            if (DateTime.Now <= r.Deadline)
                return false;
            SealIfNeeded(r, "hidden");
            r.Updated = DateTime.Now;
            return true;
        }

        /// <summary>
        /// 获取词条当前违规状态；发现词条已修改则转入待审核并通知管理/超管
        /// </summary>
        public View? GetView(int wikiId)
        {
            lock (FileLock)
            {
                var records = ReadAll();
                var r = records.Where(x => x.WikiId == wikiId && x.Status != "resolved")
                    .OrderByDescending(x => x.Id).FirstOrDefault();
                if (r is null)
                    return null;
                var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId && !x.Deleted);
                if (wiki is null)
                    return null;
                bool changed = false;
                if (r.Status == "active" && (wiki.LastActive > r.Started.AddMilliseconds(500) || wiki.Updated > r.Started.AddMilliseconds(500)))
                {
                    r.Status = "review";
                    r.SubmittedAt = DateTime.Now;
                    r.Updated = DateTime.Now;
                    NotifyAdminsReview(r);
                    changed = true;
                }
                if (HideIfOverdue(r))
                    changed = true;
                if (changed)
                    WriteAll(records);
                var remain = (r.Deadline - DateTime.Now).TotalHours;
                return new View
                {
                    HasViolation = true,
                    RecordId = r.Id,
                    WikiId = r.WikiId,
                    LastOperationTime = r.Updated.ToString("yyyy-MM-dd HH:mm"),
                    Status = r.Status,
                    Clause = r.Clause,
                    Description = r.Description,
                    Hours = r.Hours,
                    Deadline = r.Deadline.ToString("yyyy-MM-dd HH:mm"),
                    RemainingHours = remain > 0 ? Math.Round(remain, 1) : 0,
                    WikiTitle = wiki.Title ?? ""
                };
            }
        }

        /// <summary>
        /// 管理员设置违规提醒
        /// </summary>
        public bool Set(int wikiId, string? clause, string? description, int hours, out string? errmsg)
        {
            errmsg = null;
            if (wikiId <= 0) { errmsg = "词条ID无效"; return false; }
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId && !x.Deleted);
            if (wiki is null) { errmsg = "找不到指定词条"; return false; }
            description = (description ?? "").Trim();
            clause = (clause ?? "").Trim();
            if (description.Length == 0) { errmsg = "请填写描述"; return false; }
            if (description.Length > 200) description = description[..200];
            if (clause.Length > 100) clause = clause[..100];
            if (hours < 1 || hours > 24) { errmsg = "修改时限须为1到24小时"; return false; }
            lock (FileLock)
            {
                var records = ReadAll();
                var old = records.Where(x => x.WikiId == wikiId && x.Status != "resolved")
                    .OrderByDescending(x => x.Id).FirstOrDefault();
                var now = DateTime.Now;
                var r = new Record
                {
                    Id = (records.Count == 0 ? 0 : records.Max(x => x.Id)) + 1,
                    WikiId = wikiId,
                    Clause = clause,
                    Description = description,
                    Hours = hours,
                    Started = now,
                    Deadline = now.AddHours(hours),
                    Status = "active",
                    CreatedBy = userIdProvider.Get(),
                    Updated = now
                };
                if (old is not null)
                {
                    UnsealIfNeeded(old);
                    old.Status = "resolved";
                    old.Updated = now;
                    CloseReviewNotifications(old);
                }
                records.Add(r);
                NotifyOwner(r, wiki.OwnerUserId);
                WriteAll(records);
            }
            return true;
        }

        /// <summary>
        /// 处理“已修改”审核通知：消除或退回重新更改
        /// </summary>
        public bool Answer(int notificationId, bool accept, out string? errmsg)
        {
            errmsg = null;
            var n = notificationRepo.All.FirstOrDefault(x => x.Id == notificationId && !x.Deleted);
            if (n is null || n.Type != NotifType.ViolationReview)
            { errmsg = "找不到待处理的违规审核"; return false; }
            if (n.Receiver != userIdProvider.Get())
            { errmsg = "只能处理发给自己的审核"; return false; }
            lock (FileLock)
            {
                var records = ReadAll();
                var r = records.FirstOrDefault(x => x.Id == n.Param2);
                if (r is null || r.Status == "resolved")
                { errmsg = "违规记录不存在或已处理"; return false; }
                var now = DateTime.Now;
                if (accept)
                {
                    UnsealIfNeeded(r);
                    r.Status = "resolved";
                    r.Updated = now;
                    CloseReviewNotifications(r);
                    //关闭未读的违规通知
                    var noticeIds = notificationRepo.All
                        .Where(x => !x.Deleted && x.Type == NotifType.WikiReminder && x.Param1 == r.WikiId)
                        .Select(x => x.Id).ToList();
                    if (noticeIds.Count > 0)
                        notificationRepo.RemoveRangeByIds(noticeIds);
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    notificationRepo.Add(new Notification
                    {
                        Sender = userIdProvider.Get(),
                        Type = NotifType.ViolationResult,
                        Receiver = wiki?.OwnerUserId ?? 0,
                        Param1 = r.WikiId,
                        Param2 = 1,
                        Read = false
                    });
                }
                else
                {
                    UnsealIfNeeded(r);
                    r.Status = "active";
                    r.Started = now;
                    r.Deadline = now.AddHours(r.Hours);
                    r.SubmittedAt = null;
                    r.Updated = now;
                    CloseReviewNotifications(r);
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    if (wiki is not null)
                        NotifyOwner(r, wiki.OwnerUserId);
                }
                WriteAll(records);
            }
            return true;
        }

        /// <summary>
        /// 管理端直接处理违规记录：消除或退回重新更改
        /// </summary>
        public bool AdminHandle(int recordId, bool accept, out string? errmsg)
        {
            errmsg = null;
            lock (FileLock)
            {
                var records = ReadAll();
                var r = records.FirstOrDefault(x => x.Id == recordId);
                if (r is null || r.Status == "resolved")
                { errmsg = "违规记录不存在或已处理"; return false; }
                var now = DateTime.Now;
                if (accept)
                {
                    UnsealIfNeeded(r);
                    r.Status = "resolved";
                    r.Updated = now;
                    CloseReviewNotifications(r);
                    var noticeIds = notificationRepo.All
                        .Where(x => !x.Deleted && x.Type == NotifType.WikiReminder && x.Param1 == r.WikiId)
                        .Select(x => x.Id).ToList();
                    if (noticeIds.Count > 0)
                        notificationRepo.RemoveRangeByIds(noticeIds);
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    notificationRepo.Add(new Notification
                    {
                        Sender = userIdProvider.Get(),
                        Type = NotifType.ViolationResult,
                        Receiver = wiki?.OwnerUserId ?? 0,
                        Param1 = r.WikiId,
                        Param2 = 1,
                        Read = false
                    });
                }
                else
                {
                    UnsealIfNeeded(r);
                    r.Status = "active";
                    r.Started = now;
                    r.Deadline = now.AddHours(r.Hours);
                    r.SubmittedAt = null;
                    r.Updated = now;
                    CloseReviewNotifications(r);
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    if (wiki is not null)
                        NotifyOwner(r, wiki.OwnerUserId);
                }
                WriteAll(records);
            }
            return true;
        }

        /// <summary>
        /// 定时检查词条是否已被修改，修改后转入待审核并通知管理/超管
        /// </summary>
        public void ScanForEdits()
        {
            lock (FileLock)
            {
                var records = ReadAll();
                bool changed = false;
                foreach (var r in records.Where(x => x.Status == "active"))
                {
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    if (wiki is null)
                        continue;
                    if (wiki.LastActive > r.Started.AddMilliseconds(500) || wiki.Updated > r.Started.AddMilliseconds(500))
                    {
                        r.Status = "review";
                        r.SubmittedAt = DateTime.Now;
                        r.Updated = DateTime.Now;
                        NotifyAdminsReview(r);
                        changed = true;
                    }
                }
                if (changed)
                    WriteAll(records);
            }
        }

        /// <summary>
        /// 定时检查超时记录并隐藏词条
        /// </summary>
        public void AutoHideOverdue()
        {
            lock (FileLock)
            {
                var records = ReadAll();
                bool changed = false;
                foreach (var r in records.Where(x => x.Status == "active" || x.Status == "review"))
                {
                    if (HideIfOverdue(r))
                        changed = true;
                }
                if (changed)
                    WriteAll(records);
            }
        }

        /// <summary>
        /// 管理端查看当前违规（含超时已隐藏）
        /// </summary>
        public List<View> ListActive()
        {
            lock (FileLock)
            {
                var records = ReadAll();
                var result = new List<View>();
                foreach (var r in records.Where(x => x.Status != "resolved").OrderByDescending(x => x.Id))
                {
                    var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == r.WikiId && !x.Deleted);
                    if (wiki is null) continue;
                    result.Add(new View
                    {
                        HasViolation = true,
                        RecordId = r.Id,
                        WikiId = r.WikiId,
                        LastOperationTime = r.Updated.ToString("yyyy-MM-dd HH:mm"),
                        Status = r.Status,
                        Clause = r.Clause,
                        Description = r.Description,
                        Hours = r.Hours,
                        Deadline = r.Deadline.ToString("yyyy-MM-dd HH:mm"),
                        RemainingHours = Math.Max(0, Math.Round((r.Deadline - DateTime.Now).TotalHours, 1)),
                        WikiTitle = wiki.Title ?? ""
                    });
                }
                return result;
            }
        }
    }
}
