using FCloud3.Repos.Files;
using FCloud3.Repos.Sys;
using FCloud3.Services.Files.Storage.Abstractions;

namespace FCloud3.Services.Etc
{
    /// <summary>首页每日新闻：大事件 + 小新闻列表，配置驱动</summary>
    public class DailyNewsService(
        DailyNewsRepo dailyNewsRepo,
        FileItemRepo fileItemRepo,
        FileDirRepo fileDirRepo,
        IStorage storage)
    {
        private readonly DailyNewsRepo _repo = dailyNewsRepo;
        private readonly FileItemRepo _fileItemRepo = fileItemRepo;
        private readonly FileDirRepo _fileDirRepo = fileDirRepo;
        private readonly IStorage _storage = storage;

        /// <summary>获取每日新闻配置（无配置返回 null）</summary>
        public DailyNewsDto? Get()
        {
            var row = _repo.GetFirst();
            if (row is null)
                return null;
            var dto = new DailyNewsDto
            {
                MainTitle = row.MainTitle,
                MainLink = row.MainLink,
                MainImageFileItemId = row.MainImageFileItemId,
                SmallNews = DailyNewsRepo.ParseSmallNews(row.SmallNewsJson)
            };
            if (row.MainImageFileItemId is int fid)
            {
                var storePath = _fileItemRepo.GetStorePathName(fid);
                if (storePath is not null)
                    dto.MainImageUrl = _storage.FullUrl(storePath);
            }
            return dto;
        }

        /// <summary>保存每日新闻配置（权限在控制器校验，管理及以上可调用）</summary>
        public bool Save(DailyNewsSaveRequest req, int operatorUserId, out string? errmsg)
        {
            _repo.SaveConfig(req.MainTitle, req.MainLink, req.MainImageFileItemId,
                req.SmallNews ?? [], operatorUserId);
            errmsg = null;
            return true;
        }

        /// <summary>编辑页大事件选图：图片库（gx 文件夹）内的图片列表</summary>
        public List<DailyNewsImageItem> GetImagesForEdit()
        {
            var gxDir = _fileDirRepo.Existing.FirstOrDefault(x => x.UrlPathName == "gx");
            if (gxDir is null)
                return [];
            return _fileItemRepo.GetByDirId(gxDir.Id)
                .OrderByDescending(x => x.Updated)
                .Select(x => new DailyNewsImageItem(
                    x.Id,
                    x.DisplayName ?? x.StorePathName ?? $"文件{x.Id}",
                    _storage.FullUrl(x.StorePathName ?? "")))
                .ToList();
        }
    }

    public class DailyNewsDto
    {
        public string? MainTitle { get; set; }
        public string? MainLink { get; set; }
        public int? MainImageFileItemId { get; set; }
        public string? MainImageUrl { get; set; }
        public List<SmallNewsDto> SmallNews { get; set; } = [];
    }

    public class DailyNewsSaveRequest
    {
        public string? MainTitle { get; set; }
        public string? MainLink { get; set; }
        public int? MainImageFileItemId { get; set; }
        public List<SmallNewsDto>? SmallNews { get; set; }
    }

    public record DailyNewsImageItem(int FileItemId, string Name, string Url);
}
