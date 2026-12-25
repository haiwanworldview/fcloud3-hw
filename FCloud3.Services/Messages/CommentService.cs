using FCloud3.Entities.Messages;
using FCloud3.Repos.Messages;
using FCloud3.Services.Identities;
using FCloud3.Entities.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Files;
using FCloud3.Services.Files.Storage.Abstractions;
using System.Text.RegularExpressions;

namespace FCloud3.Services.Messages
{
    public class CommentService(
        CommentRepo commentRepo,
        UserRepo userRepo,
        MaterialRepo materialRepo,
        UserService userService,
        NotificationService notificationService,
        IStorage storage,
        IOperatingUserIdProvider userIdProvider)
    {
        private readonly IStorage _storage = storage;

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
                    var mentioned = FindMentions(comment.Content);
                    if (mentioned.Count > 0)
                        notificationService.CommentMention(comment.TargetObjId, createdId, mentioned);
                }
            }
            return success;
        }

        /// <summary>
        /// 评论内容中最多提醒的人数
        /// </summary>
        private const int maxMentions = 10;

        /// <summary>
        /// 从评论内容中解析被@的用户：@后紧跟合法的用户名字符，按用户名精确匹配现有用户
        /// </summary>
        private List<string> FindMentionNames(string? content)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(content))
                return result;
            var names = Regex.Matches(content, @"@([A-Za-z0-9_\u4E00-\u9FA5]+)")
                .Select(x => x.Groups[1].Value)
                .Distinct()
                .ToList();
            foreach (var name in names)
            {
                if (result.Count >= maxMentions)
                    break;
                if (userRepo.GetByName(name).Any())
                    result.Add(name);
            }
            return result;
        }

        private List<int> FindMentions(string? content)
        {
            var result = new List<int>();
            foreach (var name in FindMentionNames(content))
            {
                var uid = userRepo.GetByName(name).Select(x => x.Id).FirstOrDefault();
                if (uid > 0 && !result.Contains(uid))
                    result.Add(uid);
            }
            return result;
        }

        /// <summary>评论图片允许的扩展名</summary>
        private static readonly HashSet<string> imageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp"
        };

        /// <summary>单条评论图片大小上限：20MB</summary>
        public const int MaxCommentImageBytes = 20 * 1024 * 1024;

        /// <summary>
        /// 上传评论图片，保存到 comment/ 目录，返回存储相对路径
        /// </summary>
        public bool TryUploadImage(Stream stream, long byteCount, string? fileName, out string storePath, out string? errmsg)
        {
            storePath = "";
            var name = Path.GetFileName((fileName ?? "").Trim());
            var extension = Path.GetExtension(name);
            if (string.IsNullOrWhiteSpace(extension) || !imageExtensions.Contains(extension))
            {
                errmsg = "仅支持 png/jpg/jpeg/gif/webp/bmp 图片";
                return false;
            }
            if (byteCount <= 0)
            {
                errmsg = "文件为空，无法发送";
                return false;
            }
            if (byteCount > MaxCommentImageBytes)
            {
                errmsg = "图片不能超过 20MB";
                return false;
            }
            var path = $"comment/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            if (!_storage.Save(stream, path, out errmsg))
                return false;
            storePath = path;
            return true;
        }

        /// <summary>
        /// 读取评论图片，仅允许读取 comment/ 目录下的文件
        /// </summary>
        public bool TryReadImage(string? path, out Stream? stream, out string mimeType, out string? errmsg)
        {
            stream = null;
            mimeType = "image/png";
            errmsg = null;
            if (string.IsNullOrWhiteSpace(path)
                || !path.StartsWith("comment/")
                || path.Contains("..")
                || path.Contains("\\"))
            {
                errmsg = "图片路径无效";
                return false;
            }
            stream = _storage.Read(path);
            if (stream is null)
            {
                errmsg = "图片不存在";
                return false;
            }
            mimeType = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                ".bmp" => "image/bmp",
                _ => "image/png"
            };
            return true;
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
            root.PopulateReplies(all, users, materials, userService.AvatarFullUrl, 0, FindMentionNames);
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
            /// <summary>
            /// 该评论中真实@到的用户名，供前端精确高亮
            /// </summary>
            public List<string> MentionedNames { get; set; } = [];
            public List<CommentViewResult> Replies { get; set; } = [];
            public void PopulateReplies(
                List<Comment> allc,
                List<UserCacheModel> allu,
                List<MaterialCacheModel> allm,
                Func<string?, string> avtSrc,
                int layer,
                Func<string?, List<string>>? mentionResolver = null)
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
                        Time = x.Created.ToString("yyyy-MM-dd HH:mm"),
                        MentionedNames = mentionResolver?.Invoke(content) ?? []
                    };
                });
                Replies.ForEach(r => r.PopulateReplies(allc, allu, allm, avtSrc, layer, mentionResolver));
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
