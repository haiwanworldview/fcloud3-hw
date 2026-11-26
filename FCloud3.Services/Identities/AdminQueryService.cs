using FCloud3.Entities.Identities;
using FCloud3.Entities.Messages;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Messages;
using FCloud3.Repos.Wiki;
using FCloud3.Repos.Files;
using FCloud3.Services.Files.Storage.Abstractions;
using FCloud3.Services.Etc;
using FCloud3.Services.Messages;
using FCloud3.Services.Files;
using FCloud3.Services.Wiki;

namespace FCloud3.Services.Identities
{
    /// <summary>
    /// 管理员操作页的 ID 查询：按用户 / 用户组 / 词条分别汇总展示信息
    /// </summary>
    public class AdminQueryService(
        UserRepo userRepo,
        UserGroupRepo userGroupRepo,
        UserToGroupRepo userToGroupRepo,
        WikiItemRepo wikiItemRepo,
        MaterialRepo materialRepo,
        FileItemRepo fileItemRepo,
        UserService userService,
        WikiItemService wikiItemService,
        MaterialService materialService,
        FileItemService fileItemService,
        IStorage storage,
        CommentRepo commentRepo,
        OpRecordRepo opRecordRepo,
        LatestWorkService latestWorkService,
        NotificationService notificationService)
    {
        private static string Time(DateTime? t)
            => t is null ? "" : t.Value.ToString("yyyy-MM-dd HH:mm");

        public UserDetail? QueryUser(int id, out string? errmsg)
        {
            var u = userRepo.All.FirstOrDefault(x => x.Id == id);
            if (u is null)
            {
                errmsg = "找不到指定用户";
                return null;
            }
            var level = u.Deleted ? "已注销" : UserTypes.Readable(u.Type);

            var lastOp = opRecordRepo.All
                .Where(x => !x.Deleted && x.CreatorUserId == id)
                .OrderByDescending(x => x.Created)
                .Select(x => new { x.Content, x.Created })
                .FirstOrDefault();

            var lastWork = latestWorkService.Get(id).FirstOrDefault();
            var lastCmt = commentRepo.All
                .Where(x => !x.Deleted && x.CreatorUserId == id)
                .OrderByDescending(x => x.Created)
                .Select(x => new { x.Content, x.Created })
                .FirstOrDefault();

            var groups = (
                from r in userToGroupRepo.All
                from g in userGroupRepo.All
                where !r.Deleted && !g.Deleted
                where r.UserId == id && r.GroupId == g.Id
                where r.Type == UserToGroupType.Member
                select new { g.Id, g.Name }
            ).ToList();

            errmsg = null;
            return new UserDetail()
            {
                Id = u.Id,
                Name = u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? ""),
                RawName = u.Name ?? "",
                Type = (int)u.Type,
                Level = level,
                Email = u.Email ?? "",
                LastOperation = lastOp?.Content ?? "",
                LastOperationTime = Time(lastOp?.Created ?? u.Updated),
                LastWork = lastWork is null ? "" : $"{lastWork.Title}（{(lastWork.Type == LatestWorkService.LatestWorkType.Wiki ? "词条" : "文件")}）",
                LastWorkTime = lastWork?.Time ?? "",
                LastComment = lastCmt?.Content ?? "",
                LastCommentTime = Time(lastCmt?.Created),
                Groups = string.Join("、", groups.Select(x => $"{x.Name}(ID:{x.Id})")),
                Deleted = u.Deleted
            };
        }

        public GroupDetail? QueryGroup(int id, out string? errmsg)
        {
            var g = userGroupRepo.All.FirstOrDefault(x => x.Id == id);
            if (g is null)
            {
                errmsg = "找不到指定用户组";
                return null;
            }
            var owner = userRepo.All.FirstOrDefault(x => x.Id == g.OwnerUserId);
            int memberCount = userToGroupRepo.All
                .Count(x => !x.Deleted && x.GroupId == id && x.Type == UserToGroupType.Member);
            var lastOp = opRecordRepo.All
                .Where(x => !x.Deleted && x.TargetType == OpRecordTargetType.UserGroup && x.ObjA == id)
                .OrderByDescending(x => x.Created)
                .Select(x => new { x.Content, x.Created })
                .FirstOrDefault();
            errmsg = null;
            return new GroupDetail()
            {
                Id = g.Id,
                Name = g.Name ?? "",
                Owner = owner is null ? "??" : (owner.Deleted ? $"{owner.Name}（已注销）" : (owner.Name ?? "??")),
                MemberCount = memberCount,
                Created = Time(g.Created),
                LastOperation = lastOp?.Content ?? "",
                LastOperationTime = Time(lastOp?.Created ?? g.Updated),
                Deleted = g.Deleted
            };
        }

        /// <summary>
        /// 给词条所有者与创建人发送违规提醒通知
        /// </summary>
        public bool RemindWiki(int wikiId, string? content, out string? errmsg)
        {
            errmsg = null;
            if (wikiId <= 0)
            {
                errmsg = "词条ID无效";
                return false;
            }
            var wiki = wikiItemRepo.All.FirstOrDefault(x => x.Id == wikiId && !x.Deleted);
            if (wiki is null)
            {
                errmsg = "找不到指定词条";
                return false;
            }
            content = (content ?? "").Trim();
            if (content.Length == 0)
            {
                errmsg = "请填写提醒内容";
                return false;
            }
            if (content.Length > Comment.contentMaxLength)
                content = content[..Comment.contentMaxLength];
            var reminder = new Comment
            {
                TargetType = CommentTargetType.WikiReminder,
                TargetObjId = wikiId,
                ReplyingTo = 0,
                Rate = 0,
                Content = content,
                HiddenByUser = 0
            };
            var createdId = commentRepo.TryAddAndGetId(reminder, out errmsg);
            if (createdId <= 0)
                return false;
            notificationService.WikiReminder(wikiId, createdId);
            return true;
        }

        public MaterialDetail? QueryMaterial(int id, out string? errmsg)
        {
            var m = materialRepo.All.FirstOrDefault(x => x.Id == id);
            if (m is null)
            {
                errmsg = "找不到指定素材";
                return null;
            }
            var creator = userRepo.All.FirstOrDefault(x => x.Id == m.CreatorUserId);
            string creatorName = creator is null
                ? "??"
                : (creator.Deleted ? $"{creator.Name}（已注销）" : (creator.Name ?? "??"));
            string src = string.IsNullOrWhiteSpace(m.StorePathName) ? "" : storage.FullUrl(m.StorePathName);
            errmsg = null;
            return new MaterialDetail()
            {
                Id = m.Id,
                Name = m.Name ?? "",
                Desc = m.Desc ?? "",
                Src = src,
                StorePathName = m.StorePathName ?? "",
                Creator = creatorName,
                Created = Time(m.Created),
                Updated = Time(m.Updated),
                Hidden = ContentHiddenService.IsHidden(ContentHiddenKind.Material, m.Id),
                Status = m.Deleted ? "已删除" : (ContentHiddenService.IsHidden(ContentHiddenKind.Material, m.Id) ? "已隐藏" : "正常"),
                Deleted = m.Deleted
            };
        }

        public FileDetail? QueryFile(int id, out string? errmsg)
        {
            var f = fileItemRepo.All.FirstOrDefault(x => x.Id == id);
            if (f is null)
            {
                errmsg = "找不到指定文件";
                return null;
            }
            var creator = userRepo.All.FirstOrDefault(x => x.Id == f.CreatorUserId);
            string creatorName = creator is null
                ? "??"
                : (creator.Deleted ? $"{creator.Name}（已注销）" : (creator.Name ?? "??"));
            string src = string.IsNullOrWhiteSpace(f.StorePathName) ? "" : storage.FullUrl(f.StorePathName);
            errmsg = null;
            return new FileDetail()
            {
                Id = f.Id,
                Name = f.DisplayName ?? "",
                Src = src,
                StorePathName = f.StorePathName ?? "",
                Creator = creatorName,
                Created = Time(f.Created),
                Updated = Time(f.Updated),
                Hidden = ContentHiddenService.IsHidden(ContentHiddenKind.FileItem, f.Id),
                Status = f.Deleted ? "已删除" : (ContentHiddenService.IsHidden(ContentHiddenKind.FileItem, f.Id) ? "已隐藏" : "正常"),
                Deleted = f.Deleted
            };
        }

        public bool AdminResetUserPwd(int id, string? pwd, out string? errmsg)
            => userService.AdminSetPassword(id, pwd, out errmsg);

        public bool AdminRenameUser(int id, string? name, out string? errmsg)
            => userService.AdminRename(id, name, out errmsg);

        public bool AdminSetUserType(int id, UserType type, UserType operatorType, out string? errmsg)
            => userService.SetUserType(id, type, operatorType, out errmsg);

        public bool AdminSetWikiSealed(int id, bool sealedFlag, out string? errmsg)
            => wikiItemService.SetSealed(id, sealedFlag, out errmsg);

        public bool AdminSetWikiTitle(int id, string? title, out string? errmsg)
        {
            var w = wikiItemRepo.All.FirstOrDefault(x => x.Id == id);
            if (w is null)
            {
                errmsg = "找不到指定词条";
                return false;
            }
            title = (title ?? "").Trim();
            if (title.Length == 0)
            {
                errmsg = "词条名称不能为空";
                return false;
            }
            if (title.Length > WikiItem.titleMaxLength)
            {
                errmsg = $"词条名称最多{WikiItem.titleMaxLength}字";
                return false;
            }
            if (title == w.Title)
            {
                errmsg = null;
                return true;
            }
            return wikiItemService.EditInfo(id, title, w.Description, w.UrlPathName,
                w.AllowCopy, w.CoverFileId, out errmsg);
        }

        public bool AdminSetWikiUrlPath(int id, string? urlPathName, out string? errmsg)
        {
            var w = wikiItemRepo.All.FirstOrDefault(x => x.Id == id);
            if (w is null)
            {
                errmsg = "找不到指定词条";
                return false;
            }
            urlPathName = (urlPathName ?? "").Trim();
            if (urlPathName.Length == 0)
            {
                errmsg = "词条链接不能为空";
                return false;
            }
            if (urlPathName.Length > WikiItem.urlPathNameMaxLength)
            {
                errmsg = $"词条链接最多{WikiItem.urlPathNameMaxLength}字符";
                return false;
            }
            if (urlPathName == w.UrlPathName)
            {
                errmsg = null;
                return true;
            }
            return wikiItemService.EditInfo(id, w.Title, w.Description, urlPathName,
                w.AllowCopy, w.CoverFileId, out errmsg);
        }

        public bool AdminSetMaterialHidden(int id, bool hidden, out string? errmsg)
        {
            var m = materialRepo.All.FirstOrDefault(x => x.Id == id);
            if (m is null)
            {
                errmsg = "找不到指定素材";
                return false;
            }
            if (m.Deleted)
            {
                errmsg = "已删除的素材不能设置隐藏";
                return false;
            }
            ContentHiddenService.SetHidden(ContentHiddenKind.Material, id, hidden);
            errmsg = null;
            return true;
        }

        public bool AdminDeleteMaterial(int id, out string? errmsg)
        {
            if (!materialService.Delete(id, out errmsg))
                return false;
            ContentHiddenService.SetHidden(ContentHiddenKind.Material, id, false);
            return true;
        }

        public bool AdminSetFileHidden(int id, bool hidden, out string? errmsg)
        {
            var f = fileItemRepo.All.FirstOrDefault(x => x.Id == id);
            if (f is null)
            {
                errmsg = "找不到指定文件";
                return false;
            }
            if (f.Deleted)
            {
                errmsg = "已删除的文件不能设置隐藏";
                return false;
            }
            ContentHiddenService.SetHidden(ContentHiddenKind.FileItem, id, hidden);
            errmsg = null;
            return true;
        }

        public bool AdminDeleteFile(int id, out string? errmsg)
        {
            if (!fileItemService.Delete(id, out errmsg))
                return false;
            ContentHiddenService.SetHidden(ContentHiddenKind.FileItem, id, false);
            return true;
        }

        public WikiDetail? QueryWiki(int id, out string? errmsg)
        {
            var w = wikiItemRepo.All.FirstOrDefault(x => x.Id == id);
            if (w is null)
            {
                errmsg = "找不到指定词条";
                return null;
            }
            string userName(int uid)
            {
                var u = userRepo.All.FirstOrDefault(x => x.Id == uid);
                if (u is null)
                    return "??";
                return u.Deleted ? $"{u.Name}（已注销）" : (u.Name ?? "??");
            }
            var updaterId = opRecordRepo.All
                .Where(x => !x.Deleted && x.TargetType == OpRecordTargetType.WikiItem && x.ObjA == id)
                .OrderByDescending(x => x.Created)
                .Select(x => x.CreatorUserId)
                .FirstOrDefault();
            if (updaterId == 0)
                updaterId = w.CreatorUserId;
            int reportCount = commentRepo.All
                .Count(x => !x.Deleted && x.TargetType == CommentTargetType.WikiReport && x.TargetObjId == id);
            string status = "不隐藏";
            if (w.Hidden || w.Sealed)
                status = "隐藏";
            else if (WikiAccessSettingService.DenyTourist(id))
                status = "仅对游客隐藏";
            errmsg = null;
            return new WikiDetail()
            {
                Id = w.Id,
                Title = w.Title ?? "",
                UrlPathName = w.UrlPathName ?? "",
                Creator = userName(w.CreatorUserId),
                Created = Time(w.Created),
                Owner = userName(w.OwnerUserId),
                Updater = userName(updaterId),
                LastActive = Time(w.LastActive),
                ReportCount = reportCount,
                Status = status,
                Hidden = w.Hidden,
                Sealed = w.Sealed,
                Deleted = w.Deleted
            };
        }

        public class UserDetail
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string RawName { get; set; } = "";
            public int Type { get; set; }
            public string Level { get; set; } = "";
            public string Email { get; set; } = "";
            public string LastOperation { get; set; } = "";
            public string LastOperationTime { get; set; } = "";
            public string LastWork { get; set; } = "";
            public string LastWorkTime { get; set; } = "";
            public string LastComment { get; set; } = "";
            public string LastCommentTime { get; set; } = "";
            public string Groups { get; set; } = "";
            public bool Deleted { get; set; }
        }

        public class GroupDetail
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string Owner { get; set; } = "";
            public int MemberCount { get; set; }
            public string Created { get; set; } = "";
            public string LastOperation { get; set; } = "";
            public string LastOperationTime { get; set; } = "";
            public bool Deleted { get; set; }
        }

        public class MaterialDetail
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string Desc { get; set; } = "";
            public string Src { get; set; } = "";
            public string StorePathName { get; set; } = "";
            public string Creator { get; set; } = "";
            public string Created { get; set; } = "";
            public string Updated { get; set; } = "";
            public string Status { get; set; } = "";
            public bool Hidden { get; set; }
            public bool Deleted { get; set; }
        }

        public class FileDetail
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string Src { get; set; } = "";
            public string StorePathName { get; set; } = "";
            public string Creator { get; set; } = "";
            public string Created { get; set; } = "";
            public string Updated { get; set; } = "";
            public string Status { get; set; } = "";
            public bool Hidden { get; set; }
            public bool Deleted { get; set; }
        }

        public class WikiDetail
        {
            public int Id { get; set; }
            public string Title { get; set; } = "";
            public string UrlPathName { get; set; } = "";
            public string Creator { get; set; } = "";
            public string Created { get; set; } = "";
            public string Owner { get; set; } = "";
            public string Updater { get; set; } = "";
            public string LastActive { get; set; } = "";
            public int ReportCount { get; set; }
            public string Status { get; set; } = "";
            public bool Hidden { get; set; }
            public bool Sealed { get; set; }
            public bool Deleted { get; set; }
        }
    }
}
