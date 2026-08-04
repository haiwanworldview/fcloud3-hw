using FCloud3.Entities.Identities;
using FCloud3.Entities.Wiki;
using FCloud3.Repos.Etc;
using FCloud3.Repos.Files;
using FCloud3.Repos.Identities;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Files.Storage.Abstractions;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;

namespace FCloud3.Services.Etc
{
    public class WikiCenteredHomePageService(
        WikiItemRepo wikiItemRepo,
        WikiToDirRepo wikiToDirRepo,
        FileDirRepo fileDirRepo,
        UserRepo userRepo,
        MaterialRepo materialRepo,
        WikiParaRepo wikiParaRepo,
        FileItemRepo fileItemRepo,
        LatestWikiExchangeService latestWikiExchangeService,
        IOperatingUserIdProvider userIdProvider,
        IStorage storage,
        IConfiguration config)
    {
        private readonly WikiItemRepo _wikiItemRepo = wikiItemRepo;
        private readonly WikiToDirRepo _wikiToDirRepo = wikiToDirRepo;
        private readonly FileDirRepo _fileDirRepo = fileDirRepo;
        private readonly UserRepo _userRepo = userRepo;
        private readonly MaterialRepo _materialRepo = materialRepo;
        private readonly WikiParaRepo _wikiParaRepo = wikiParaRepo;
        private readonly FileItemRepo _fileItemRepo = fileItemRepo;
        private readonly IOperatingUserIdProvider _userIdProvider = userIdProvider;
        private readonly IStorage _storage = storage;
        private readonly IConfiguration _config = config;

        private int CoverImgSizeLimit => CoverImgSizeLimitConfig.Value;
        private Lazy<int> CoverImgSizeLimitConfig = new(() =>
        {
            var configVal = config["WikiSelected:CoverImgSizeLimit"];
            if (int.TryParse(configVal, out int val))
                return val;
            return 1000 * 1000;
        });

        public WikiCenteredHomePage Get(int latestCount)
        {
            latestCount = Math.Clamp(latestCount, 3, 20);
            int nearCount = 30;
            int randRange = 300;
            int sameOwnerMax = 2;

            var tops = (
                from w in _wikiItemRepo.ExistingAndNotSealedAndEdited.HavingPara(_wikiItemRepo._ctx)
                from dd in _fileDirRepo.Existing
                from d in _fileDirRepo.Existing
                from wd in _wikiToDirRepo.Existing
                where wd.WikiId == w.Id && wd.DirId == dd.Id
                where d.Id == dd.RootDir
                group w by d into wdg
                orderby wdg.Key.Updated descending
                select new {
                    Wiki = wdg
                        .OrderByDescending(x => x.LastActive)
                        .Select(x => new { x.UrlPathName, x.Title })
                        .FirstOrDefault(),
                    FileDir = new
                    {
                        UrlPathName = wdg.Key.UrlPathName,
                        Name = wdg.Key.Name
                    },
                })
                .Take(nearCount).ToList();

            var topPairs = tops.ConvertAll(x => new WikiCenteredHomePage.Pair(
                x.Wiki.UrlPathName,
                x.Wiki.Title,
                x.FileDir.UrlPathName,
                x.FileDir.Name));

            int latestTakeCount = latestCount * 4;
            var latestWikisRaw = _wikiItemRepo.ExistingAndNotSealedAndEdited
                .HavingPara(_wikiItemRepo._ctx)
                .OrderByDescending(x => x.LastActive)
                .Take(latestTakeCount).ToList()
                .ConvertAll(x => new WikiInfoRaw(
                    x.Id, x.OwnerUserId, x.UrlPathName, x.Title, x.CoverFileId, x.LastActive));
            var removing = new HashSet<WikiInfoRaw>();
            Dictionary<int, int> ownerWorkCount = [];
            latestWikisRaw.ForEach(x =>
            {
                ownerWorkCount.TryGetValue(x.OwnerId, out int count);
                ownerWorkCount[x.OwnerId] = count + 1;
                if(count + 1 > sameOwnerMax)
                    removing.Add(x);
            });
            latestWikisRaw = latestWikisRaw.Except(removing).Take(latestCount).ToList();

            var randFromWikiIds = _wikiItemRepo.ExistingAndNotSealed
                .HavingPara(_wikiItemRepo._ctx)
                .OrderByDescending(x => x.LastActive)
                .Select(x => x.Id)
                .Take(randRange).ToList();
            var randedWikisIds = RandomPick(randFromWikiIds, latestWikisRaw.Count);
            var randomWikisRaw = _wikiItemRepo.GetRangeByIdsOrdered(randedWikisIds, x
                => x.Select(w => new { w.Id, w.UrlPathName, w.Title, w.OwnerUserId, w.LastActive, w.CoverFileId })
                    .ToDictionary(
                        w => w.Id,
                        w => new WikiCenteredHomePage.WikiWithOwner(
                            w.Id, w.UrlPathName ?? "??", w.Title ?? "??", w.OwnerUserId, w.LastActive, w.CoverFileId)));

            int uid = _userIdProvider.Get();
            if (uid > 0)
            {
                //如果当前是登录用户，那么找出包含其拥有词条最多的顶级文件夹，并插入到第一个位置
                var containingMine = (
                    from w in _wikiItemRepo.ExistingAndNotSealed.Where(x => x.OwnerUserId == uid).HavingPara(_wikiItemRepo._ctx)
                    from dd in _fileDirRepo.Existing
                    from d in _fileDirRepo.Existing
                    from wd in _wikiToDirRepo.Existing
                    where wd.WikiId == w.Id && wd.DirId == dd.Id
                    where d.Id == dd.RootDir
                    group w by d
                    into wdg
                    orderby wdg.Count() descending
                    select new
                    {
                        Wiki = wdg
                            .OrderByDescending(x => x.LastActive)
                            .Select(x => new { x.UrlPathName, x.Title })
                            .FirstOrDefault(),
                        FileDir = new
                        {
                            UrlPathName = wdg.Key.UrlPathName,
                            Name = wdg.Key.Name
                        }
                    }).Take(1).ToList();
                var containingMinePairs = containingMine.ConvertAll(x => new WikiCenteredHomePage.Pair(
                    x.Wiki.UrlPathName,
                    x.Wiki.Title,
                    x.FileDir.UrlPathName,
                    x.FileDir.Name));
                topPairs.RemoveAll(x => containingMinePairs.Any(c => c.DPath == x.DPath));
                topPairs.InsertRange(0, containingMinePairs);
            }

            var latestOwners = latestWikisRaw.ConvertAll(x => x.OwnerId);
            var randomOwners = randomWikisRaw.ConvertAll(x => x.Owner);
            var owners = latestOwners.Union(randomOwners);
            var avtInfo = (
                from u in _userRepo.Existing
                from m in _materialRepo.Existing
                where owners.Contains(u.Id)
                where u.AvatarMaterialId == m.Id
                select new { Uid = u.Id, m.StorePathName })
                .ToList();
            var latestWikiIds = latestWikisRaw.ConvertAll(x => x.Id);
            var sizeLimit = CoverImgSizeLimit;
            var potentialCovers = (
                from f in _fileItemRepo.Existing
                from p in _wikiParaRepo.Existing
                where latestWikiIds.Contains(p.WikiItemId)
                where p.Type == WikiParaType.File && f.Id == p.ObjectId
                where f.ByteCount < sizeLimit
                orderby p.Order
                select new PotentialCover(p.WikiItemId, f.StorePathName))
                .ToList();
            var latestWikiItems = _wikiItemRepo.GetRangeByIdsOrdered(latestWikiIds, x => x.ToDictionary(w => w.Id, w => w));

            List<WikiCenteredHomePage.WikiWithAvt> latestWikis = latestWikisRaw.ConvertAll(x =>
            {
                var avt = avtInfo.Find(y => y.Uid == x.OwnerId)?.StorePathName;
                string avtUrl = avt is { } ? _storage.FullUrl(avt) : User.defaultAvatar;
                var wikiItem = latestWikiItems.Find(w => w.Id == x.Id);
                string? coverUrl = ResolveCoverUrl(wikiItem, potentialCovers);
                return new WikiCenteredHomePage.WikiWithAvt(x.UrlPathName, x.Title, avtUrl, x.Active, coverUrl);
            });
            var randomWikiIds = randomWikisRaw.ConvertAll(x => x.Id);
            var randomWikiItems = _wikiItemRepo.GetRangeByIdsOrdered(randomWikiIds, x => x.ToDictionary(w => w.Id, w => w));
            List<WikiCenteredHomePage.WikiWithAvt> randomWikis = randomWikisRaw.ConvertAll(x =>
            {
                var avt = avtInfo.Find(y => y.Uid == x.Owner)?.StorePathName;
                string avtUrl = avt is { } ? _storage.FullUrl(avt) : User.defaultAvatar;
                var wikiItem = randomWikiItems.Find(w => w.Id == x.Id);
                string? coverUrl = ResolveCoverUrl(wikiItem, []);
                return new WikiCenteredHomePage.WikiWithAvt(x.Path, x.Title, avtUrl, x.Active, coverUrl);
            });
            foreach (var pulled in latestWikiExchangeService.GetItems())
            {
                if(pulled.Url is { } && pulled.Avt is { } && pulled.Text is { })
                {
                    latestWikis.Add(new WikiCenteredHomePage.WikiWithAvt(
                        pulled.Url, pulled.Text, pulled.Avt, pulled.Time));
                }
            }
            latestWikis = latestWikis
                .OrderByDescending(x => x.Active)
                .Take(latestCount).ToList();
            var now = DateTime.Now;
            var displayIfWithin = TimeSpan.FromHours(4);
            latestWikis.ForEach(w =>
            {
                TimeSpan passed = now - w.Active;
                if (passed <= displayIfWithin)
                {
                    var hr = passed.TotalHours;
                    var min = passed.TotalMinutes;
                    if (hr > 1)
                        w.TimeInfo = $"{Math.Floor(hr)}小时前";
                    else if (min > 1)
                        w.TimeInfo = $"{Math.Floor(passed.TotalMinutes)}分钟前";
                    else
                        w.TimeInfo = $"{Math.Floor(passed.TotalSeconds)}秒前";
                }
            });
            
            var model = new WikiCenteredHomePage(latestWikis, randomWikis, topPairs);
            return model;
        }

        private string? ResolveCoverUrl(WikiItem? wiki, List<PotentialCover> potentialCovers)
        {
            if (wiki?.CoverFileId is { } coverId)
            {
                var coverFile = _fileItemRepo.GetById(coverId);
                if (coverFile?.StorePathName is { } storePathName && IsImage(storePathName))
                    return _storage.FullUrl(storePathName);
            }
            var coverStoreName = potentialCovers
                .Find(c => c.WikiItemId == wiki?.Id && IsImage(c.StorePathName ?? ""))
                ?.StorePathName;
            return coverStoreName is { } ? _storage.FullUrl(coverStoreName) : null;
        }

        private record PotentialCover(int WikiItemId, string? StorePathName);

        private static string[] coverExts = [".png", ".jpg", ".jpeg", ".svg", ".webp", ".gif", ".bmp"];
        private static bool IsImage(string fileName)
        {
            return coverExts.Any(e => fileName.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        }

        
        private static List<int> RandomPick(List<int> fromIds, int maxCount)
        {
            var r = new Random();
            if (fromIds.Count <= maxCount)
                return fromIds;
            var res = new List<int>();
            while (res.Count < maxCount)
            {
                var idx = r.Next(0, fromIds.Count);
                var selected = fromIds[idx];
                fromIds.RemoveAt(idx);
                res.Add(selected);
            }
            return res;
        }
        
        public class WikiCenteredHomePage
        {
            public WikiCenteredHomePage(List<WikiWithAvt> latestWikis, List<WikiWithAvt> randomWikis, List<Pair> topDirs)
            {
                LatestWikis = latestWikis;
                RandomWikis = randomWikis;
                TopDirs = topDirs;
            }
            public List<WikiWithAvt> LatestWikis { get; set; }
            public List<WikiWithAvt> RandomWikis { get; set; }
            public List<Pair> TopDirs { get; set; }
            public struct Pair(
                string wikiUrlPathName, string wikiTitle,
                string fileDirUrlPathName, string fileDirName)
            {
                public string WPath { get; set; } = wikiUrlPathName;
                public string WTitle { get; set; } = wikiTitle;
                public string DPath { get; set; } = fileDirUrlPathName;
                public string DName { get; set; } = fileDirName;
            }  
            public class Wiki(string urlPathName, string title, DateTime active)
            {
                public string Path { get; set; } = urlPathName;
                public string Title { get; set; } = title;
                public string? TimeInfo { get; set; }
                [JsonIgnore]
                public DateTime Active { get; set; } = active;
            }
            public class WikiWithAvt(string urlPathName, string title, string avt, DateTime active, string? coverUrl = null) 
                :Wiki(urlPathName, title, active)
            {
                public string Avt { get; set; } = avt;
                public string? CoverUrl { get; set; } = coverUrl;
            }
            public class WikiWithOwner(int id, string urlPathName, string title, int owner, DateTime active, int? coverFileId) 
                :Wiki(urlPathName, title, active)
            {
                public int Id { get; set; } = id;
                public int Owner { get; set; } = owner;
                public int? CoverFileId { get; set; } = coverFileId;
            }
            public struct FileDir(string urlPathName, string name)
            {
                public string Path { get; set; } = urlPathName;
                public string Name { get; set; } = name;
            }
        }
        private class WikiInfoRaw(int id, int ownerId, string? urlPathName, string? title, int? coverFileId, DateTime lastActive)
        {
            public int Id { get; } = id;
            public int OwnerId { get; } = ownerId;
            public string UrlPathName { get; } = urlPathName ?? "??";
            public string Title { get; } = title ?? "??";
            public int? CoverFileId { get; } = coverFileId;
            public DateTime Active { get; } = lastActive;
        }
    }
}