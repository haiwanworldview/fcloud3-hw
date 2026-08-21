using FCloud3.Entities.Wiki;
using FCloud3.Repos.Files;
using FCloud3.Repos.Wiki;
using FCloud3.Services.Files.Storage.Abstractions;
using Microsoft.Extensions.Configuration;

namespace FCloud3.Services.Wiki.Support
{
    public class WikiCoverService(
        WikiParaRepo wikiParaRepo,
        FileItemRepo fileItemRepo,
        IStorage storage,
        IConfiguration config)
    {
        private int CoverImgSizeLimit => CoverImgSizeLimitConfig.Value;
        private Lazy<int> CoverImgSizeLimitConfig = new(() =>
        {
            var configVal = config["WikiSelected:CoverImgSizeLimit"];
            if (int.TryParse(configVal, out int val))
                return val;
            return 1000 * 1000;
        });

        public List<PotentialCover> GetPotentialCovers(List<int> wikiIds)
        {
            var sizeLimit = CoverImgSizeLimit;
            return (
                from f in fileItemRepo.Existing
                from p in wikiParaRepo.Existing
                where wikiIds.Contains(p.WikiItemId)
                where p.Type == WikiParaType.File && f.Id == p.ObjectId
                where f.ByteCount < sizeLimit
                orderby p.Order
                select new PotentialCover(p.WikiItemId, f.StorePathName))
                .ToList();
        }

        public string? ResolveCoverUrl(WikiItem? wiki, List<PotentialCover> potentialCovers)
        {
            if (wiki?.CoverFileId is { } coverId)
            {
                var coverFile = fileItemRepo.GetById(coverId);
                if (coverFile?.StorePathName is { } storePathName && IsImage(storePathName))
                    return storage.FullUrl(storePathName);
            }
            var coverStoreName = potentialCovers
                .Find(c => c.WikiItemId == wiki?.Id && IsImage(c.StorePathName ?? ""))
                ?.StorePathName;
            return coverStoreName is { } ? storage.FullUrl(coverStoreName) : null;
        }

        public record PotentialCover(int WikiItemId, string? StorePathName);

        private static string[] coverExts = [".png", ".jpg", ".jpeg", ".svg", ".webp", ".gif", ".bmp"];
        private static bool IsImage(string fileName)
        {
            return coverExts.Any(e => fileName.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        }
    }
}
