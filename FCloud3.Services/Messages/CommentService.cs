using FCloud3.Entities.Messages;
using FCloud3.Repos.Messages;
using FCloud3.Services.Identities;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Files;

namespace FCloud3.Services.Messages
{
    public class CommentService(
        CommentRepo commentRepo,
        UserRepo userRepo,
        MaterialRepo materialRepo,
        UserService userService,
        NotificationService notificationService,
        IOperatingUserIdProvider userIdProvider)
    {

        public bool Create(Comment comment, out string? errmsg)
        {
            var createdId = commentRepo.TryAddAndGetId(comment, out errmsg);
            bool success = createdId > 0;
            if(success)
            {
                if (comment.TargetType == CommentTargetType.Wiki)
                {
                    if(comment.ReplyingTo == 0)
                        notificationService.CommentWiki(comment.TargetObjId, createdId);
                    else
                        notificationService.CommentWikiReply(comment.TargetObjId, createdId, comment.ReplyingTo);
                }
            }
            return success;
        }

        /// <summary>
        /// 举报词条：把举报内容存成一条 WikiReport 记录，并通知所有管理员
        /// </summary>
        public bool ReportWiki(int wikiId, string? content, out string? errmsg)
        {
            errmsg = null;
            if (wikiId <= 0)
            {
                errmsg = "词条ID无效";
                return false;
            }
            content = (content ?? "").Trim();
            if (content.Length == 0)
            {
                errmsg = "请填写举报内容";
                return false;
            }
            if (content.Length > Comment.contentMaxLength)
                content = content[..Comment.contentMaxLength];
            var report = new Comment
            {
                TargetType = CommentTargetType.WikiReport,
                TargetObjId = wikiId,
                ReplyingTo = 0,
                Rate = 0,
                Content = content,
                HiddenByUser = 0
            };
            var createdId = commentRepo.TryAddAndGetId(report, out errmsg);
            if (createdId <= 0)
                return false;
            notificationService.WikiReport(wikiId, createdId);
            return true;
        }

        /// <summary>
        /// 举报评论：把举报理由存成一条 CommentReport 记录，并通知所有管理员
        /// </summary>
        public bool ReportComment(int commentId, string? content, out string? errmsg)
        {
            errmsg = null;
            if (commentId <= 0)
            {
                errmsg = "评论ID无效";
                return false;
            }
            var target = commentRepo.GetById(commentId);
            if (target is null || target.Deleted)
            {
                errmsg = "找不到指定评论";
                return false;
            }
            if (target.TargetType != CommentTargetType.Wiki)
            {
                errmsg = "该评论不支持举报";
                return false;
            }
            if (target.IsHidden())
            {
                errmsg = "该评论已被隐藏";
                return false;
            }
            content = (content ?? "").Trim();
            if (content.Length == 0)
            {
                errmsg = "请填写举报理由";
                return false;
            }
            if (content.Length > Comment.contentMaxLength)
                content = content[..Comment.contentMaxLength];
            var report = new Comment
            {
                TargetType = CommentTargetType.CommentReport,
                TargetObjId = commentId,
                ReplyingTo = 0,
                Rate = 0,
                Content = content,
                HiddenByUser = 0
            };
            var createdId = commentRepo.TryAddAndGetId(report, out errmsg);
            if (createdId <= 0)
                return false;
            notificationService.CommentReport(target.TargetObjId, createdId);
            return true;
        }

        /// <summary>
        /// 管理/超管隐藏或取消隐藏评论
        /// </summary>
        public bool SetHidden(int id, bool hidden, out string? errmsg)
        {
            var cmt = commentRepo.GetById(id);
            if (cmt is null || cmt.Deleted)
            {
                errmsg = "找不到指定评论";
                return false;
            }
            return commentRepo.SetHidden(cmt, hidden, out errmsg);
        }

        public bool HideComment(int id, bool noAuthCheck, out string? errmsg)
        {
            var uid = userIdProvider.Get();
            var cmt = commentRepo.GetById(id);
            if (cmt is null)
            {
                errmsg = "找不到指定评论";
                return false;
            }
            bool auth = noAuthCheck;//一般是“是管理员”，有权删
            if (!auth && cmt.CreatorUserId == uid)//发评论的人有权删
                auth = true;
            if (!auth)
            {
                errmsg = "无权删除该评论";
                return false;
            }
            return commentRepo.HideComment(cmt, out errmsg);
        }

        public List<CommentViewResult> View(CommentTargetType type, int objId)
        {
            var all = commentRepo.GetComments(type, objId).OrderBy(x => x.Created).ToList();
            var uid = userIdProvider.Get();
            var isAdmin = (userRepo.CachedItemById(uid)?.Type ?? UserType.Tourist) >= UserType.Admin;
            if (!isAdmin)
                all = all.Where(x => !x.IsHidden()).ToList();
            if (all.Count == 0)
                return [];
            var relatedUsers = all.Select(x => x.CreatorUserId).ToList();
            var hider = all.Select(x => x.HiddenByUser).ToList();
            relatedUsers.AddRange(hider);
            relatedUsers = relatedUsers.Distinct().ToList();
            var users = userRepo.CachedItemsByIds(relatedUsers);
            var relatedMaterials = users.Select(x => x.AvatarMaterialId).Distinct().ToList();
            var materials = materialRepo.CachedItemsByIds(relatedMaterials);
            var root = new CommentViewResult() { Id = 0 };
            root.PopulateReplies(all, users, materials, userService.AvatarFullUrl, 0);
            root.Replies.Reverse();
            return root.Replies;
        }

        /// <summary>
        /// 最大缩进级数，可根据需要调整
        /// </summary>
        private const int maxCommentIndent = 2;
        public class CommentViewResult
        {
            public int Id { get; set; }
            public string? Content { get; set; }
            public bool Hidden { get; set; }
            public byte Rate { get; set; }
            public int UserId { get; set; }
            public string? UserName { get; set; }
            public string? UserAvtSrc { get; set; }
            public string? Time { get; set; }
            /// <summary>
            /// 缩进层级显示时为0，如果被扁平化了则会赋值为其父级Id
            /// </summary>
            public int Replying { get; set; }
            public List<CommentViewResult> Replies { get; set; } = [];
            public void PopulateReplies(
                List<Comment> allc,
                List<UserCacheModel> allu,
                List<MaterialCacheModel> allm,
                Func<string?, string> avtSrc,
                int layer)
            {
                if (layer > allc.Count)
                    throw new Exception("评论加载异常");
                layer++;
                Replies = allc.FindAll(x => x.ReplyingTo == Id).ConvertAll(x => {
                    var owner = allu.FirstOrDefault(u => u.Id == x.CreatorUserId);
                    var ownerAvtMat = allm.FirstOrDefault(m => m.Id == owner?.AvatarMaterialId);
                    var avt = avtSrc(ownerAvtMat?.PathName);
                    var content = x.Content;
                    var hidden = x.IsHidden();
                    return new CommentViewResult
                    {
                        Id = x.Id,
                        Content = content,
                        Hidden = hidden,
                        Rate = x.Rate,
                        UserId = x.CreatorUserId,
                        UserName = owner?.Name ?? "??",
                        UserAvtSrc = avt,
                        Time = x.Created.ToString("yyyy-MM-dd HH:mm")
                    };
                });
                Replies.ForEach(r => r.PopulateReplies(allc, allu, allm, avtSrc, layer));
                if (layer > maxCommentIndent)
                    Replies = GetChildrenFlatened(allc, true) ?? [];
            }

            /// <summary>
            /// 递归地将内部的后代级评论全部扁平化，
            /// 除了目前层级的直属子级（isMasterCall为true）保持Replying为0之外，<br/>
            /// 其他孙级以下的评论需要被拿出来，并在Replying赋值其父级的id
            /// 前端拿到数据后会自动引用其父级的发送者名称和部分正文
            /// </summary>
            /// <param name="allc">本主题下全部评论</param>
            /// <param name="isMasterCall">是第一次调用（并非递归调用）</param>
            /// <returns></returns>
            public List<CommentViewResult>? GetChildrenFlatened(List<Comment> allc, bool isMasterCall)
            {
                if (this.Replies.Count == 0)
                    return null;
                List<CommentViewResult> res = [];
                Replies.ForEach(r => {
                    if (!isMasterCall)
                        r.Replying = allc.Find(x => x.Id == r.Id)?.ReplyingTo ?? 0; 
                    res.Add(r);
                    var descendents = r.GetChildrenFlatened(allc, false);
                    if(descendents is not null)
                        res.AddRange(descendents);
                });
                Replies.Clear();
                return res;
            }
        }
    }
}
